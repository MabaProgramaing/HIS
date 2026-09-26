using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Quotation lifecycle (spec §6.4).</summary>
public enum SupplierQuotationStatus
{
    Captured = 1,
    Awarded = 2,
    PartiallyAwarded = 3,
    NotAwarded = 4,
    Expired = 5,
}

/// <summary>Per-line award outcome, with the reason recorded either way (spec §6.4).</summary>
public enum QuotationLineAwardState
{
    Pending = 1,
    Awarded = 2,
    NotAwarded = 3,
}

/// <summary>
/// A supplier's priced response to an RFQ (spec §6.4). Bound to the exact
/// <see cref="RfqVersion"/> it answered, so a buyer can see when a quote was made against terms that
/// have since been amended. Lines are awarded individually — split sourcing across suppliers is
/// normal — and both awarded and non-awarded reasons are stored for the audit trail.
/// </summary>
public sealed class SupplierQuotation : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid RequestForQuotationId { get; private set; }

    /// <summary>The RFQ version this quotation answered — a later amendment makes it stale (spec §6.3).</summary>
    public int RfqVersion { get; private set; }

    public Guid SupplierId { get; private set; }

    public SupplierQuotationStatus Status { get; private set; }

    public string Currency { get; private set; } = null!;

    public DateOnly? ValidFrom { get; private set; }

    public DateOnly? ValidUntil { get; private set; }

    public int? LeadTimeDays { get; private set; }

    public string? PaymentTerms { get; private set; }

    public string? DeliveryTerms { get; private set; }

    public decimal? TaxPercent { get; private set; }

    public decimal? DiscountPercent { get; private set; }

    public string? SupplierReference { get; private set; }

    private readonly List<SupplierQuotationLine> _lines = [];

    public IReadOnlyCollection<SupplierQuotationLine> Lines => _lines.AsReadOnly();

    private SupplierQuotation()
    {
    }

    public static SupplierQuotation Create(
        Func<Guid, string> numberFactory, Guid requestForQuotationId, int rfqVersion, Guid supplierId,
        string currency, DateOnly? validFrom, DateOnly? validUntil, int? leadTimeDays,
        string? paymentTerms, string? deliveryTerms, decimal? taxPercent, decimal? discountPercent,
        string? supplierReference)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (requestForQuotationId == Guid.Empty)
            throw new ArgumentException("RFQ is required.", nameof(requestForQuotationId));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.", nameof(currency));

        if (validFrom is not null && validUntil is not null && validUntil < validFrom)
            throw new ArgumentException("The validity period ends before it starts.", nameof(validUntil));

        if (leadTimeDays is < 0)
            throw new ArgumentException("Lead time cannot be negative.", nameof(leadTimeDays));

        var quotation = new SupplierQuotation
        {
            RequestForQuotationId = requestForQuotationId,
            RfqVersion = rfqVersion,
            SupplierId = supplierId,
            Status = SupplierQuotationStatus.Captured,
            Currency = currency.Trim().ToUpperInvariant(),
            ValidFrom = validFrom,
            ValidUntil = validUntil,
            LeadTimeDays = leadTimeDays,
            PaymentTerms = Trim(paymentTerms),
            DeliveryTerms = Trim(deliveryTerms),
            TaxPercent = taxPercent,
            DiscountPercent = discountPercent,
            SupplierReference = Trim(supplierReference),
        };

        var number = numberFactory(quotation.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Quotation number is required.", nameof(numberFactory));
        quotation.Number = number.Trim();

        return quotation;
    }

    public void AddLine(Guid rfqLineId, Guid itemId, decimal quantity, decimal unitPrice, bool isAvailable, string? notes)
    {
        if (Status != SupplierQuotationStatus.Captured)
            throw new InvalidOperationException($"Lines can only be edited on a captured quotation; this one is {Status}.");

        _lines.Add(SupplierQuotationLine.Create(rfqLineId, itemId, quantity, unitPrice, isAvailable, notes));
    }

    /// <summary>True when <paramref name="asOf"/> falls outside the quoted validity period (spec §6.4).</summary>
    public bool IsExpiredAsOf(DateOnly asOf) =>
        (ValidUntil is not null && asOf > ValidUntil) || (ValidFrom is not null && asOf < ValidFrom);

    public decimal GrossTotal => _lines.Where(l => l.IsAvailable).Sum(l => l.LineTotal);

    public decimal NetTotal
    {
        get
        {
            var afterDiscount = GrossTotal * (1m - (DiscountPercent ?? 0m) / 100m);
            return afterDiscount * (1m + (TaxPercent ?? 0m) / 100m);
        }
    }

    /// <summary>
    /// Awards one line to this supplier. <paramref name="allowExpired"/> must be set explicitly by a
    /// caller holding the override permission — an expired quotation is otherwise unusable (spec §6.4).
    /// </summary>
    public void AwardLine(Guid quotationLineId, string? rationale, DateOnly asOf, bool allowExpired)
    {
        if (Status is SupplierQuotationStatus.NotAwarded or SupplierQuotationStatus.Expired)
            throw new InvalidOperationException($"Cannot award a line on a {Status} quotation.");

        if (IsExpiredAsOf(asOf) && !allowExpired)
            throw new InvalidOperationException("The quotation is outside its validity period; awarding it requires an authorized exception.");

        var line = Line(quotationLineId);
        if (!line.IsAvailable)
            throw new InvalidOperationException("The supplier marked this line unavailable; it cannot be awarded.");

        line.Award(rationale);
        RecomputeStatus();
    }

    public void DeclineLine(Guid quotationLineId, string? reason)
    {
        Line(quotationLineId).Decline(reason);
        RecomputeStatus();
    }

    public void MarkExpired()
    {
        if (Status is SupplierQuotationStatus.Awarded or SupplierQuotationStatus.PartiallyAwarded)
            throw new InvalidOperationException($"Cannot expire a {Status} quotation.");

        Status = SupplierQuotationStatus.Expired;
    }

    private void RecomputeStatus()
    {
        var awarded = _lines.Count(l => l.AwardState == QuotationLineAwardState.Awarded);
        var declined = _lines.Count(l => l.AwardState == QuotationLineAwardState.NotAwarded);

        Status = awarded switch
        {
            0 when declined == _lines.Count => SupplierQuotationStatus.NotAwarded,
            0 => SupplierQuotationStatus.Captured,
            _ when awarded == _lines.Count => SupplierQuotationStatus.Awarded,
            _ => SupplierQuotationStatus.PartiallyAwarded,
        };
    }

    private SupplierQuotationLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException($"Line '{lineId}' is not on this quotation.");

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>One priced line on a supplier quotation (spec §6.4).</summary>
public sealed class SupplierQuotationLine : AuditableEntity
{
    public Guid SupplierQuotationId { get; private set; }

    public Guid RfqLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    /// <summary>False when the supplier cannot supply this line at all (spec §6.4).</summary>
    public bool IsAvailable { get; private set; }

    public QuotationLineAwardState AwardState { get; private set; }

    /// <summary>Why this line was awarded, or why it was not — both are kept (spec §6.4).</summary>
    public string? AwardRationale { get; private set; }

    public string? Notes { get; private set; }

    private SupplierQuotationLine()
    {
    }

    internal static SupplierQuotationLine Create(
        Guid rfqLineId, Guid itemId, decimal quantity, decimal unitPrice, bool isAvailable, string? notes)
    {
        if (rfqLineId == Guid.Empty)
            throw new ArgumentException("RFQ line is required.", nameof(rfqLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive.", nameof(quantity));

        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        return new SupplierQuotationLine
        {
            RfqLineId = rfqLineId,
            ItemId = itemId,
            Quantity = quantity,
            UnitPrice = unitPrice,
            IsAvailable = isAvailable,
            AwardState = QuotationLineAwardState.Pending,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public decimal LineTotal => Quantity * UnitPrice;

    internal void Award(string? rationale)
    {
        AwardState = QuotationLineAwardState.Awarded;
        AwardRationale = string.IsNullOrWhiteSpace(rationale) ? AwardRationale : rationale.Trim();
    }

    internal void Decline(string? reason)
    {
        AwardState = QuotationLineAwardState.NotAwarded;
        AwardRationale = string.IsNullOrWhiteSpace(reason) ? AwardRationale : reason.Trim();
    }
}
