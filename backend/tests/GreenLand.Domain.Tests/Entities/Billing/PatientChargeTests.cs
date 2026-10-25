using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

/// <summary>A dispensed medication charge: priced or waiting for a price, shrunk by returns, credited after invoicing.</summary>
public class PatientChargeTests
{
    private static readonly DateTimeOffset At = new(2026, 10, 5, 7, 0, 0, TimeSpan.Zero);

    private static PatientCharge Dispensed(decimal quantity = 4m, decimal? price = 2.50m) =>
        PatientCharge.CaptureDispensed(Guid.NewGuid(), null, Guid.NewGuid(), "Paracetamol 500mg", quantity, price, At, Guid.NewGuid());

    [Fact]
    public void AnUnpricedCharge_CannotBeInvoiced_UntilItIsPriced()
    {
        var charge = Dispensed(price: null);

        Assert.False(charge.IsPriced);
        Assert.Throws<InvalidOperationException>(() => charge.MarkInvoiced(Guid.NewGuid()));

        charge.SetPrice(3m);
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);

        Assert.Equal(PatientChargeStatus.Invoiced, charge.Status);
        Assert.Equal(12m, charge.Amount);
        Assert.Equal(1, charge.InvoiceLineNumber);
    }

    [Fact]
    public void AReturnAfterInvoicing_BecomesCreditDue_NeverMoreThanWasCharged()
    {
        var charge = Dispensed();
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);

        charge.ApplyReturn(3m, At);
        charge.ApplyReturn(3m, At);

        Assert.Equal(4m, charge.CreditDueQuantity);
        Assert.Equal(4m, charge.Quantity);
    }

    [Fact]
    public void ACredit_MovesQuantityFromDueToCredited_AndCanBeUndone()
    {
        var charge = Dispensed();
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);
        charge.ApplyReturn(2m, At);

        charge.ApplyCredit(2m);
        Assert.Equal(0m, charge.CreditDueQuantity);
        Assert.Equal(2m, charge.CreditedQuantity);

        charge.UndoCredit(2m);
        Assert.Equal(2m, charge.CreditDueQuantity);
        Assert.Throws<ArgumentOutOfRangeException>(() => charge.ApplyCredit(3m));
    }

    [Fact]
    public void ReleasingFromACancelledInvoice_DropsWhatCameBack()
    {
        var charge = Dispensed();
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);
        charge.ApplyReturn(1m, At);

        charge.ReleaseFromInvoice();

        Assert.Equal(PatientChargeStatus.Pending, charge.Status);
        Assert.Equal(3m, charge.Quantity);
        Assert.Equal(0m, charge.CreditDueQuantity);
        Assert.Null(charge.InvoiceLineNumber);
    }

    [Fact]
    public void AFullyReturnedCharge_ReleasedFromItsInvoice_IsVoided()
    {
        var charge = Dispensed();
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);
        charge.ApplyReturn(4m, At);

        charge.ReleaseFromInvoice();

        Assert.Equal(PatientChargeStatus.Voided, charge.Status);
        Assert.Equal(PatientCharge.ReturnedReason, charge.VoidReason);
    }

    [Fact]
    public void ACreditedCharge_CannotBeHandedBackByItsInvoice()
    {
        var charge = Dispensed();
        charge.MarkInvoiced(Guid.NewGuid(), invoiceLineNumber: 1);
        charge.ApplyReturn(1m, At);
        charge.ApplyCredit(1m);

        Assert.Throws<InvalidOperationException>(charge.ReleaseFromInvoice);
    }
}
