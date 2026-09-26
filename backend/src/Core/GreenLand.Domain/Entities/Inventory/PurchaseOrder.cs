using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class PurchaseOrder : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public PurchaseOrderStatus Status { get; private set; }

    /// <summary>The approved requisition this order sources, when it came from one (spec §6.5).</summary>
    public Guid? SourceRequisitionId { get; private set; }

    /// <summary>The awarded quotation this order was raised from, when it came from one (spec §6.5).</summary>
    public Guid? SourceQuotationId { get; private set; }

    public string? Currency { get; private set; }

    public string? PaymentTerms { get; private set; }

    public string? DeliveryTerms { get; private set; }

    public decimal? TaxPercent { get; private set; }

    public decimal? DiscountPercent { get; private set; }

    /// <summary>Recorded when the order is closed while lines still have open quantity (spec §34).</summary>
    public string? ClosureExplanation { get; private set; }

    /// <summary>
    /// Who approved this order, and when (HIS-180).
    ///
    /// <para>
    /// <b>Approving a purchase order committed money to a supplier and left no trace of who did it.</b>
    /// <see cref="Approve"/> took no arguments and this aggregate had no approver field, so the only record
    /// was <c>AuditableEntity.LastModifiedBy</c> — a mutable username, overwritten by the next edit. The
    /// absence was the more conspicuous for sitting next to <c>PurchaseOrderAmendment.AmendedByUserId</c>:
    /// the aggregate already recorded who <em>amended</em> an order.
    /// </para>
    ///
    /// <para>
    /// Nullable, and the two nulls mean different things. Orders approved before HIS-180 have no approver
    /// because nothing stored one. New ones can also be null on the <b>workflow replay</b> path, where the
    /// approval happened on the platform and the recorded decision is looked up rather than assumed — an
    /// auto-approving definition genuinely has no human actor, and writing a fabricated one would be worse
    /// than an honest null. <b>The interactive path refuses instead</b>: its handler will not approve for an
    /// unauthenticated caller.
    /// </para>
    /// </summary>
    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private readonly List<PurchaseOrderLine> _lines = [];

    public IReadOnlyCollection<PurchaseOrderLine> Lines => _lines.AsReadOnly();

    private readonly List<PurchaseOrderDeliverySchedule> _deliverySchedules = [];

    public IReadOnlyCollection<PurchaseOrderDeliverySchedule> DeliverySchedules => _deliverySchedules.AsReadOnly();

    private readonly List<PurchaseOrderAmendment> _amendments = [];

    public IReadOnlyCollection<PurchaseOrderAmendment> Amendments => _amendments.AsReadOnly();

    private PurchaseOrder()
    {
    }

    public static PurchaseOrder Create(string number, Guid supplierId, Guid warehouseId)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Purchase order number is required.", nameof(number));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        return new PurchaseOrder
        {
            Number = number.Trim(),
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Status = PurchaseOrderStatus.Draft
        };
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, instead of the caller minting a second, separately-random value that risks
    /// colliding with another one created around the same time.
    /// </summary>
    public static PurchaseOrder Create(Func<Guid, string> numberFactory, Guid supplierId, Guid warehouseId)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var purchaseOrder = new PurchaseOrder
        {
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Status = PurchaseOrderStatus.Draft
        };

        var number = numberFactory(purchaseOrder.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Purchase order number is required.", nameof(numberFactory));

        purchaseOrder.Number = number.Trim();

        return purchaseOrder;
    }

    public void AddLine(Guid itemId, decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be added while the purchase order is in Draft status.");

        _lines.Add(PurchaseOrderLine.Create(itemId, orderedQuantity, bonusQuantity, unitCost));
    }

    /// <summary>
    /// Updates the header (supplier/warehouse) of a Draft purchase order. Both fields are considered
    /// fully mutable while the order remains a draft -- nothing downstream (no lines, no receipts)
    /// has committed against them yet, so there's no consistency risk in changing either.
    /// </summary>
    public void UpdateHeader(Guid supplierId, Guid warehouseId)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("The purchase order can only be edited while in Draft status.");

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        SupplierId = supplierId;
        WarehouseId = warehouseId;
    }

    /// <summary>Updates an existing line's quantity/bonus/cost. Only permitted while the order is Draft.</summary>
    public void UpdateLine(Guid lineId, decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be edited while the purchase order is in Draft status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

        line.Update(orderedQuantity, bonusQuantity, unitCost);
    }

    /// <summary>Removes an existing line. Only permitted while the order is Draft.</summary>
    public void RemoveLine(Guid lineId)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be removed while the purchase order is in Draft status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

        _lines.Remove(line);
    }

    public void Submit()
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a purchase order in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot submit a purchase order with no lines.");

        Status = PurchaseOrderStatus.Submitted;
        AddDomainEvent(new PurchaseOrderSubmittedDomainEvent(Id, Number, SupplierId, WarehouseId));
    }

    /// <summary>Marks that the order is waiting on the shared workflow platform's decision (spec §6.5).</summary>
    public void MarkPendingExternalApproval()
    {
        if (Status != PurchaseOrderStatus.Submitted)
            throw new InvalidOperationException($"Cannot send a {Status} purchase order for approval.");

        Status = PurchaseOrderStatus.PendingExternalApproval;
    }

    /// <param name="approvedByUserId">The approving user. See <see cref="ApprovedByUserId"/> for why this is
    /// nullable and what a null means on each path.</param>
    public void Approve(Guid? approvedByUserId, DateTimeOffset approvedAt)
    {
        if (Status is not (PurchaseOrderStatus.Submitted or PurchaseOrderStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot approve a purchase order in {Status} status.");

        ApprovedByUserId = approvedByUserId;
        ApprovedAt = approvedAt;
        Status = PurchaseOrderStatus.Approved;
        AddDomainEvent(new PurchaseOrderApprovedDomainEvent(Id, Number, SupplierId, WarehouseId));
    }

    /// <summary>Issues the approved order to the supplier (spec §6.5).</summary>
    public void Send(DateTimeOffset sentAt)
    {
        if (Status != PurchaseOrderStatus.Approved)
            throw new InvalidOperationException($"Only an approved purchase order can be sent; this one is {Status}.");

        Status = PurchaseOrderStatus.Sent;
        SentAt = sentAt;
    }

    public void Cancel()
    {
        if (Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.FullyReceived
            or PurchaseOrderStatus.Closed or PurchaseOrderStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a purchase order in {Status} status.");

        Status = PurchaseOrderStatus.Cancelled;
    }

    /// <summary>Sets the commercial terms. Free while Draft; afterwards it must go through <see cref="Amend"/>.</summary>
    public void SetCommercialTerms(
        string? currency, string? paymentTerms, string? deliveryTerms, decimal? taxPercent, decimal? discountPercent)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Commercial terms can only be set directly while the order is Draft; use an amendment afterwards.");

        ApplyCommercialTerms(currency, paymentTerms, deliveryTerms, taxPercent, discountPercent);
    }

    public void SetSourceReferences(Guid? sourceRequisitionId, Guid? sourceQuotationId)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Source references can only be set while the order is Draft.");

        SourceRequisitionId = sourceRequisitionId;
        SourceQuotationId = sourceQuotationId;
    }

    /// <summary>Adds a promised delivery instalment to a line (spec §6.5).</summary>
    public void AddDeliverySchedule(Guid lineId, decimal quantity, DateOnly requestedDate, string? note)
    {
        if (Status is PurchaseOrderStatus.Closed or PurchaseOrderStatus.Cancelled)
            throw new InvalidOperationException($"Cannot schedule deliveries on a {Status} purchase order.");

        var line = Line(lineId);

        var alreadyScheduled = _deliverySchedules.Where(s => s.PurchaseOrderLineId == line.Id).Sum(s => s.Quantity);
        if (alreadyScheduled + quantity > line.MaxReceivableQuantity)
            throw new InvalidOperationException("Scheduled quantities cannot exceed the line's receivable quantity.");

        _deliverySchedules.Add(PurchaseOrderDeliverySchedule.Create(line.Id, quantity, requestedDate, note));
    }

    /// <summary>
    /// Records a post-approval change as a numbered amendment rather than a silent overwrite
    /// (spec §6.5, §34). Commercial terms are applied only as part of the recorded amendment.
    /// </summary>
    public void Amend(
        string changeSummary, string? reason, Guid? amendedByUserId, DateTimeOffset amendedAt,
        string? currency = null, string? paymentTerms = null, string? deliveryTerms = null,
        decimal? taxPercent = null, decimal? discountPercent = null)
    {
        if (Status is PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("A draft order is edited directly; amendments apply after approval.");

        if (Status is PurchaseOrderStatus.Closed or PurchaseOrderStatus.Cancelled)
            throw new InvalidOperationException($"Cannot amend a {Status} purchase order.");

        _amendments.Add(PurchaseOrderAmendment.Create(
            _amendments.Count + 1, changeSummary, reason, amendedByUserId, amendedAt));

        ApplyCommercialTerms(
            currency ?? Currency, paymentTerms ?? PaymentTerms, deliveryTerms ?? DeliveryTerms,
            taxPercent ?? TaxPercent, discountPercent ?? DiscountPercent);
    }

    /// <summary>
    /// Applies a supplier confirmation (spec §6.6): confirmed dates land on the matching delivery
    /// schedules, and any date later than the one requested raises a delay event. Partial
    /// confirmation is normal, so the order only reaches SupplierConfirmed here — never a
    /// receipt-bearing state.
    /// </summary>
    public void ApplySupplierConfirmation(SupplierConfirmation confirmation)
    {
        ArgumentNullException.ThrowIfNull(confirmation);

        if (Status is not (PurchaseOrderStatus.Sent or PurchaseOrderStatus.SupplierConfirmed))
            throw new InvalidOperationException($"Cannot record a supplier confirmation against a {Status} purchase order.");

        foreach (var confirmationLine in confirmation.Lines)
        {
            if (confirmationLine.ExpectedDeliveryDate is not { } expected)
                continue;

            var schedules = _deliverySchedules
                .Where(s => s.PurchaseOrderLineId == confirmationLine.PurchaseOrderLineId && s.ConfirmedDate is null)
                .OrderBy(s => s.RequestedDate)
                .ToList();

            foreach (var schedule in schedules)
            {
                schedule.Confirm(expected);

                if (expected > schedule.RequestedDate)
                {
                    AddDomainEvent(new ShipmentDelayedDomainEvent(
                        Id, Number, SupplierId, confirmationLine.PurchaseOrderLineId, schedule.RequestedDate, expected));
                }
            }
        }

        Status = PurchaseOrderStatus.SupplierConfirmed;
    }

    /// <summary>Called by GoodsReceipt confirmation to record what was received against each line and advance status.</summary>
    public void RecordReceipt(Guid lineId, decimal quantity, decimal? receivableCeiling = null)
    {
        if (Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived
            or PurchaseOrderStatus.Sent or PurchaseOrderStatus.SupplierConfirmed))
            throw new InvalidOperationException($"Cannot receive against a purchase order in {Status} status.");

        Line(lineId).RecordReceipt(quantity, receivableCeiling);

        Status = _lines.All(l => l.IsFullyReceived)
            ? PurchaseOrderStatus.Received
            : PurchaseOrderStatus.PartiallyReceived;
    }

    /// <summary>Undoes a line's receipt when its goods receipt is voided, reopening that quantity.</summary>
    public void ReverseReceipt(Guid lineId, decimal quantity)
    {
        Line(lineId).ReverseReceipt(quantity);
        DemoteFromFullyReceivedIfReopened();
    }

    /// <summary>Records inspection rejection against a line, reopening that quantity (spec §6.5).</summary>
    public void RecordRejection(Guid lineId, decimal quantity)
    {
        Line(lineId).RecordRejection(quantity);
        DemoteFromFullyReceivedIfReopened();
    }

    /// <summary>Records a return to the supplier against a line, reopening that quantity (spec §6.5).</summary>
    public void RecordReturn(Guid lineId, decimal quantity)
    {
        Line(lineId).RecordReturn(quantity);
        DemoteFromFullyReceivedIfReopened();
    }

    /// <summary>Total quantity the supplier still owes across all lines (spec §6.5).</summary>
    public decimal TotalOpenQuantity => _lines.Sum(l => l.OpenQuantity);

    /// <summary>What the lines come to before the order's own discount and tax.</summary>
    public decimal GrossTotal => _lines.Sum(l => l.LineTotal);

    /// <summary>The order's discount in money, zero when no discount was agreed.</summary>
    public decimal DiscountAmount => Math.Round(GrossTotal * (DiscountPercent ?? 0m) / 100m, 4);

    /// <summary>Tax in money, charged on the discounted amount rather than the gross.</summary>
    public decimal TaxAmount => Math.Round((GrossTotal - DiscountAmount) * (TaxPercent ?? 0m) / 100m, 4);

    /// <summary>
    /// What the supplier will actually invoice: discount first, then tax on the remainder.
    ///
    /// Deliberately the same order of operations as <see cref="SupplierQuotation.NetTotal"/>, so a
    /// quotation and the order raised from it cannot disagree about the same numbers. Until this
    /// existed the order had no monetary total at all, and three-way match compared a supplier's
    /// tax-inclusive invoice against a pre-tax order value — which made every taxed order look like
    /// it had a variance exactly equal to its tax.
    /// </summary>
    public decimal NetTotal => Math.Round(GrossTotal - DiscountAmount + TaxAmount, 4);

    /// <summary>
    /// Closes the order (spec §34). An order with open quantity can only be closed with an explicit
    /// explanation — silently closing an unexplained shortfall would lose the fact that the supplier
    /// under-delivered.
    /// </summary>
    public void Close(string? explanation, DateTimeOffset closedAt)
    {
        if (Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Submitted
            or PurchaseOrderStatus.PendingExternalApproval or PurchaseOrderStatus.Cancelled or PurchaseOrderStatus.Closed)
            throw new InvalidOperationException($"Cannot close a purchase order in {Status} status.");

        if (TotalOpenQuantity > 0 && string.IsNullOrWhiteSpace(explanation))
            throw new InvalidOperationException("This order still has open quantity; closing it requires a recorded explanation.");

        ClosureExplanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        Status = PurchaseOrderStatus.Closed;
        ClosedAt = closedAt;
    }

    private void ApplyCommercialTerms(
        string? currency, string? paymentTerms, string? deliveryTerms, decimal? taxPercent, decimal? discountPercent)
    {
        if (taxPercent is < 0)
            throw new ArgumentException("Tax percent cannot be negative.", nameof(taxPercent));

        if (discountPercent is < 0)
            throw new ArgumentException("Discount percent cannot be negative.", nameof(discountPercent));

        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
        PaymentTerms = string.IsNullOrWhiteSpace(paymentTerms) ? null : paymentTerms.Trim();
        DeliveryTerms = string.IsNullOrWhiteSpace(deliveryTerms) ? null : deliveryTerms.Trim();
        TaxPercent = taxPercent;
        DiscountPercent = discountPercent;
    }

    /// <summary>A rejection or return reopens the order, so a fully-received status is no longer accurate.</summary>
    private void DemoteFromFullyReceivedIfReopened()
    {
        if (Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.FullyReceived && TotalOpenQuantity > 0)
            Status = PurchaseOrderStatus.PartiallyReceived;
    }

    private PurchaseOrderLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

    /// <summary>
    /// Prices one line against the contract in force and records any variance (spec §27.3: "when an
    /// active contract applies, the system displays the contract price and flags PO price variance").
    ///
    /// Raises an event only when the variance breaches tolerance, so a routine on-contract order
    /// stays quiet and the ones worth a buyer's attention are the ones that surface.
    /// </summary>
    public void RecordContractPriceCheck(
        Guid lineId, Guid contractId, string contractNumber, decimal contractPrice, decimal tolerancePercent)
    {
        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException("That line does not belong to this purchase order.");

        line.RecordContractPriceCheck(contractId, contractPrice, tolerancePercent);

        if (line.HasPriceVariance)
        {
            AddDomainEvent(new PurchaseOrderPriceVarianceDetectedDomainEvent(
                Id, Number, line.Id, line.ItemId, SupplierId,
                contractId, contractNumber, contractPrice,
                line.UnitCost ?? 0m, line.PriceVariancePercent ?? 0m));
        }
    }

    /// <summary>Lines whose price departed from the contract by more than tolerance (spec §27.3).</summary>
    public IReadOnlyCollection<PurchaseOrderLine> LinesWithPriceVariance =>
        _lines.Where(l => l.HasPriceVariance).ToList().AsReadOnly();
}
