using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesOrderTests
{
    private static readonly DateOnly OrderDate = new(2026, 3, 1);
    private static readonly Guid ItemA = Guid.NewGuid();
    private static readonly Guid ItemB = Guid.NewGuid();

    private static SalesOrder Draft(Guid? warehouseId = null) =>
        SalesOrder.Create(id => $"SO-{id:N}"[..10], Guid.NewGuid(), OrderDate, warehouseId ?? Guid.NewGuid());

    /// <summary>10 of item A at 20, 4 of item B at 50, and one installation service at 100.</summary>
    private static SalesOrder Confirmed()
    {
        var order = Draft();
        order.SetLines(
        [
            new InvoiceLineDraft(ItemA, null, 10m, 20m),
            new InvoiceLineDraft(ItemB, null, 4m, 50m),
            new InvoiceLineDraft(null, "Installation", 1m, 100m),
        ]);
        order.Submit();
        order.Confirm(DateTimeOffset.UtcNow);
        return order;
    }

    private static SalesOrderLine Line(SalesOrder order, int number) => order.Lines.Single(l => l.LineNumber == number);

    [Fact]
    public void SetLines_PricesThroughTheDiscountEngine()
    {
        var order = Draft();

        order.SetLines(
        [
            new InvoiceLineDraft(ItemA, null, 10m, 20m) { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 10m },
            new InvoiceLineDraft(null, "Installation", 1m, 100m) { Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m) },
        ]);

        Assert.Equal(300m, order.Subtotal);
        Assert.Equal(20m, order.DiscountTotal);
        Assert.Equal(15m, order.TaxTotal);
        Assert.Equal(295m, order.Total);
    }

    [Fact]
    public void SetLines_ItemsWithoutAWarehouse_Throws()
    {
        var order = SalesOrder.Create(_ => "SO-1", Guid.NewGuid(), OrderDate, warehouseId: null);

        Assert.Throws<ArgumentException>(() => order.SetLines([new InvoiceLineDraft(ItemA, null, 1m, 10m)]));
    }

    [Fact]
    public void SetLines_ServicesOnlyNeedNoWarehouse()
    {
        var order = SalesOrder.Create(_ => "SO-1", Guid.NewGuid(), OrderDate, warehouseId: null);

        order.SetLines([new InvoiceLineDraft(null, "Consulting", 2m, 75m)]);

        Assert.Equal(150m, order.Total);
    }

    [Fact]
    public void Submit_RaisesTheApprovalSeamEvent()
    {
        var order = Draft();
        order.SetLines([new InvoiceLineDraft(ItemA, null, 1m, 10m)]);

        order.Submit();

        Assert.Equal(SalesOrderStatus.Submitted, order.Status);
        var raised = Assert.Single(order.DomainEvents.OfType<SalesOrderSubmittedDomainEvent>());
        Assert.Equal(10m, raised.Total);
    }

    [Fact]
    public void Submit_WithNoLines_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Draft().Submit());
    }

    [Fact]
    public void Confirm_FromDraft_Throws()
    {
        var order = Draft();
        order.SetLines([new InvoiceLineDraft(ItemA, null, 1m, 10m)]);

        Assert.Throws<InvalidOperationException>(() => order.Confirm(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Confirm_AfterWorkflowPending_Confirms()
    {
        var order = Draft();
        order.SetLines([new InvoiceLineDraft(ItemA, null, 1m, 10m)]);
        order.Submit();
        order.MarkPendingApproval();

        order.Confirm(DateTimeOffset.UtcNow);

        Assert.Equal(SalesOrderStatus.Confirmed, order.Status);
        Assert.NotNull(order.ConfirmedAt);
    }

    [Fact]
    public void RecordReservation_BeforeConfirmation_Throws()
    {
        var order = Draft();
        order.SetLines([new InvoiceLineDraft(ItemA, null, 1m, 10m)]);

        Assert.Throws<InvalidOperationException>(() => order.RecordReservation(order.Lines.Single().Id, 1m));
    }

    [Fact]
    public void RecordReservation_EveryGoodsLineFullyHeld_IsReserved()
    {
        var order = Confirmed();

        order.RecordReservation(Line(order, 1).Id, 6m);
        Assert.Equal(SalesOrderStatus.Confirmed, order.Status);

        order.RecordReservation(Line(order, 1).Id, 4m);
        order.RecordReservation(Line(order, 2).Id, 4m);

        Assert.Equal(SalesOrderStatus.Reserved, order.Status);
        Assert.Equal(0m, Line(order, 1).OpenToReserve);
    }

    [Fact]
    public void RecordReservation_MoreThanIsOpen_Throws()
    {
        var order = Confirmed();

        Assert.Throws<InvalidOperationException>(() => order.RecordReservation(Line(order, 1).Id, 11m));
    }

    [Fact]
    public void RecordReservation_OnAService_Throws()
    {
        var order = Confirmed();

        Assert.Throws<InvalidOperationException>(() => order.RecordReservation(Line(order, 3).Id, 1m));
    }

    [Fact]
    public void RecordDelivery_DrawsDownTheReservationFirst()
    {
        var order = Confirmed();
        var line = Line(order, 1);
        order.RecordReservation(line.Id, 6m);

        var fromReserved = order.RecordDelivery(line.Id, 8m);

        Assert.Equal(6m, fromReserved);
        Assert.Equal(0m, line.ReservedQuantity);
        Assert.Equal(8m, line.DeliveredQuantity);
        Assert.Equal(2m, line.OpenToReserve);
        Assert.Equal(SalesOrderStatus.PartiallyDelivered, order.Status);
    }

    [Fact]
    public void RecordDelivery_KeepsWhatIsStillHeldForTheRest()
    {
        var order = Confirmed();
        var line = Line(order, 1);
        order.RecordReservation(line.Id, 10m);

        var fromReserved = order.RecordDelivery(line.Id, 3m);

        Assert.Equal(3m, fromReserved);
        Assert.Equal(7m, line.ReservedQuantity);
        Assert.Equal(0m, line.OpenToReserve);
    }

    [Fact]
    public void RecordDelivery_OverDelivering_Throws()
    {
        var order = Confirmed();

        Assert.Throws<InvalidOperationException>(() => order.RecordDelivery(Line(order, 2).Id, 5m));
    }

    [Fact]
    public void RecordDelivery_AService_Throws()
    {
        var order = Confirmed();

        Assert.Throws<InvalidOperationException>(() => order.RecordDelivery(Line(order, 3).Id, 1m));
    }

    [Fact]
    public void RecordDelivery_AllGoodsShipped_IsDeliveredEvenWithTheServiceUnbilled()
    {
        var order = Confirmed();

        order.RecordDelivery(Line(order, 1).Id, 10m);
        order.RecordDelivery(Line(order, 2).Id, 4m);

        Assert.Equal(SalesOrderStatus.Delivered, order.Status);
    }

    [Fact]
    public void RecordDelivery_OnceFullyDelivered_Throws()
    {
        var order = Confirmed();
        order.RecordDelivery(Line(order, 1).Id, 10m);
        order.RecordDelivery(Line(order, 2).Id, 4m);

        Assert.Throws<InvalidOperationException>(() => order.RecordDelivery(Line(order, 1).Id, 1m));
    }

    [Fact]
    public void RecordInvoicing_GoodsBeyondWhatShipped_Throws()
    {
        var order = Confirmed();
        order.RecordDelivery(Line(order, 1).Id, 3m);

        Assert.Throws<InvalidOperationException>(() => order.RecordInvoicing(Line(order, 1).Id, 4m));
    }

    [Fact]
    public void RecordInvoicing_AServiceBeforeAnyDelivery_IsAllowed()
    {
        var order = Confirmed();

        order.RecordInvoicing(Line(order, 3).Id, 1m);

        Assert.Equal(1m, Line(order, 3).InvoicedQuantity);
        Assert.Equal(SalesOrderStatus.Confirmed, order.Status);
    }

    [Fact]
    public void RecordInvoicing_EverythingBilled_IsInvoiced_AndReversingReopensIt()
    {
        var order = Confirmed();
        order.RecordDelivery(Line(order, 1).Id, 10m);
        order.RecordDelivery(Line(order, 2).Id, 4m);
        order.RecordInvoicing(Line(order, 1).Id, 10m);
        order.RecordInvoicing(Line(order, 2).Id, 4m);
        order.RecordInvoicing(Line(order, 3).Id, 1m);

        Assert.Equal(SalesOrderStatus.Invoiced, order.Status);

        order.ReverseInvoicing(Line(order, 2).Id, 4m);

        Assert.Equal(SalesOrderStatus.Delivered, order.Status);
        Assert.Equal(4m, Line(order, 2).InvoiceableQuantity);
    }

    [Fact]
    public void Cancel_WithStockStillHeld_Throws()
    {
        var order = Confirmed();
        order.RecordReservation(Line(order, 1).Id, 2m);

        Assert.Throws<InvalidOperationException>(() => order.Cancel(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_AfterReleasingTheReservation_Cancels()
    {
        var order = Confirmed();
        order.RecordReservation(Line(order, 1).Id, 2m);
        order.ReleaseReservation(Line(order, 1).Id, 2m);

        order.Cancel(DateTimeOffset.UtcNow);

        Assert.Equal(SalesOrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Cancel_AfterADelivery_Throws()
    {
        var order = Confirmed();
        order.RecordDelivery(Line(order, 1).Id, 1m);

        Assert.Throws<InvalidOperationException>(() => order.Cancel(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_AfterAServiceWasInvoiced_Throws()
    {
        var order = Confirmed();
        order.RecordInvoicing(Line(order, 3).Id, 1m);

        Assert.Throws<InvalidOperationException>(() => order.Cancel(DateTimeOffset.UtcNow));
    }
}

public class QuotationTests
{
    private static readonly DateOnly Today = new(2026, 3, 1);

    private static Quotation Sent(DateOnly? validUntil = null)
    {
        var quotation = Quotation.Create(_ => "QT-2026-000001", Guid.NewGuid(), Today, validUntil ?? Today.AddDays(30));
        quotation.SetLines([new InvoiceLineDraft(null, "Consulting", 2m, 100m)]);
        quotation.Send(DateTimeOffset.UtcNow);
        return quotation;
    }

    [Fact]
    public void Create_ValidUntilBeforeTheQuotationDate_Throws()
    {
        Assert.Throws<ArgumentException>(() => Quotation.Create(_ => "QT-1", Guid.NewGuid(), Today, Today.AddDays(-1)));
    }

    [Fact]
    public void Send_WithNoLines_Throws()
    {
        var quotation = Quotation.Create(_ => "QT-1", Guid.NewGuid(), Today, Today);

        Assert.Throws<InvalidOperationException>(() => quotation.Send(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void HeldForApproval_IsNotWithTheCustomer_UntilReleased()
    {
        var quotation = Sent();

        quotation.HoldForApproval();
        Assert.Equal(QuotationStatus.PendingApproval, quotation.Status);
        Assert.Null(quotation.SentAt);
        Assert.Throws<InvalidOperationException>(() => quotation.Accept(Today, DateTimeOffset.UtcNow));

        quotation.ReleaseApproved(DateTimeOffset.UtcNow);
        Assert.Equal(QuotationStatus.Sent, quotation.Status);
        Assert.NotNull(quotation.SentAt);
    }

    [Fact]
    public void ReleaseApproved_WhenNotPending_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Sent().ReleaseApproved(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Accept_WithinValidity_Accepts()
    {
        var quotation = Sent();

        quotation.Accept(Today.AddDays(30), DateTimeOffset.UtcNow);

        Assert.Equal(QuotationStatus.Accepted, quotation.Status);
    }

    [Fact]
    public void Accept_AfterValidity_Throws()
    {
        var quotation = Sent(Today.AddDays(5));

        Assert.Throws<InvalidOperationException>(() => quotation.Accept(Today.AddDays(6), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Expire_BeforeValidityEnds_Throws()
    {
        var quotation = Sent(Today.AddDays(5));

        Assert.Throws<InvalidOperationException>(() => quotation.Expire(Today.AddDays(5), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Expire_AfterValidityEnds_Expires()
    {
        var quotation = Sent(Today.AddDays(5));

        quotation.Expire(Today.AddDays(6), DateTimeOffset.UtcNow);

        Assert.Equal(QuotationStatus.Expired, quotation.Status);
    }

    [Fact]
    public void Revise_StartsTheNextVersionUnderTheSameNumber_AndSupersedesThisOne()
    {
        var quotation = Sent(Today.AddDays(5));
        quotation.Expire(Today.AddDays(6), DateTimeOffset.UtcNow);

        var next = quotation.Revise(Today.AddDays(6), Today.AddDays(36));

        Assert.Equal(QuotationStatus.Superseded, quotation.Status);
        Assert.Equal(QuotationStatus.Draft, next.Status);
        Assert.Equal(quotation.Number, next.Number);
        Assert.Equal(2, next.Revision);
        Assert.Equal(quotation.Id, next.PreviousRevisionId);
        Assert.Equal(quotation.CustomerId, next.CustomerId);
        Assert.Empty(next.Lines);
    }

    [Fact]
    public void Revise_AnAcceptedQuotation_Throws()
    {
        var quotation = Sent();
        quotation.Accept(Today, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => quotation.Revise(Today, Today.AddDays(30)));
    }

    [Fact]
    public void MarkConverted_OnlyOnce()
    {
        var quotation = Sent();
        quotation.Accept(Today, DateTimeOffset.UtcNow);

        quotation.MarkConverted(Guid.NewGuid());

        Assert.Equal(QuotationStatus.Converted, quotation.Status);
        Assert.Throws<InvalidOperationException>(() => quotation.MarkConverted(Guid.NewGuid()));
    }

    [Fact]
    public void MarkConverted_BeforeAcceptance_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Sent().MarkConverted(Guid.NewGuid()));
    }
}

public class DeliveryNoteTests
{
    private static DeliveryNote Note() =>
        DeliveryNote.Create(_ => "DN-2026-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 3, 2));

    [Fact]
    public void AddLine_MoreThanOrdered_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Note().AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m, 6m));
    }

    [Fact]
    public void AddLine_TheSameOrderLineTwice_Throws()
    {
        var note = Note();
        var lineId = Guid.NewGuid();
        note.AddLine(lineId, Guid.NewGuid(), 5m, 2m);

        Assert.Throws<InvalidOperationException>(() => note.AddLine(lineId, Guid.NewGuid(), 5m, 1m));
    }

    [Fact]
    public void MarkInvoiced_Twice_Throws_AndReopeningAllowsItAgain()
    {
        var note = Note();
        note.AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m, 5m);
        note.MarkInvoiced(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => note.MarkInvoiced(Guid.NewGuid()));

        note.ReopenForInvoicing();
        note.MarkInvoiced(Guid.NewGuid());

        Assert.Equal(DeliveryNoteStatus.Invoiced, note.Status);
    }
}

public class PricedSalesLineCarryOverTests
{
    private static SalesOrderLine OrderLine(InvoiceLineDraft draft, InvoiceDiscountType? headerType = null, decimal headerValue = 0m)
    {
        var order = SalesOrder.Create(_ => "SO-1", Guid.NewGuid(), new DateOnly(2026, 3, 1), Guid.NewGuid());
        order.SetLines([draft], new InvoiceDiscountTerms { DiscountType = headerType, DiscountValue = headerValue });
        return order.Lines.Single();
    }

    [Fact]
    public void DiscountValueFor_AFixedDiscountIsScaledToThePartCarried()
    {
        var line = OrderLine(new InvoiceLineDraft(Guid.NewGuid(), null, 10m, 20m) { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 30m });

        Assert.Equal(12m, line.DiscountValueFor(4m));
        Assert.Equal(30m, line.DiscountValueFor(10m));
    }

    [Fact]
    public void DiscountValueFor_RoundsThePartByTheConfiguredLineRule()
    {
        var line = OrderLine(new InvoiceLineDraft(Guid.NewGuid(), null, 6m, 20m) { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 10m });

        Assert.Equal(3.3333m, line.DiscountValueFor(2m));
        Assert.Equal(3.33m, line.DiscountValueFor(2m, new RoundingRule(2, RoundingMethod.TowardZero)));
    }

    [Fact]
    public void DiscountValueFor_APercentageCarriesAsItIs()
    {
        var line = OrderLine(new InvoiceLineDraft(Guid.NewGuid(), null, 10m, 20m) { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 15m });

        Assert.Equal(15m, line.DiscountValueFor(3m));
    }

    [Fact]
    public void CarriesOverTo_APartDeliveryPricedTheSameWay_Matches()
    {
        var taxCodeId = Guid.NewGuid();
        var draft = new InvoiceLineDraft(Guid.NewGuid(), null, 10m, 20m)
        {
            DiscountType = InvoiceDiscountType.FixedAmount,
            DiscountValue = 30m,
            Tax = InvoiceLineTax.ForCode(taxCodeId, 15m),
        };
        var ordered = OrderLine(draft);

        var invoice = SalesInvoice.Create(_ => "INV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 3, 5), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        invoice.SetLines([draft with { Quantity = 4m, DiscountValue = ordered.DiscountValueFor(4m) }]);

        Assert.True(ordered.CarriesOverTo(invoice.Lines.Single(), 4m));
    }

    [Fact]
    public void CarriesOverTo_APartThatLostItsDiscount_DoesNotMatch()
    {
        var draft = new InvoiceLineDraft(Guid.NewGuid(), null, 10m, 20m) { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 30m };
        var ordered = OrderLine(draft);

        var invoice = SalesInvoice.Create(_ => "INV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 3, 5), Guid.NewGuid(), Guid.NewGuid());
        invoice.SetLines([draft with { Quantity = 4m, DiscountType = null, DiscountValue = 0m }]);

        Assert.False(ordered.CarriesOverTo(invoice.Lines.Single(), 4m));
    }
}
