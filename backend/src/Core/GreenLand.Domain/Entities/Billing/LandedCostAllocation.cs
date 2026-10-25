using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One charge's portion allocated to one received line.</summary>
public sealed record LandedCostShare(Guid ChargeId, Guid ReceiptLineId, decimal Amount);

/// <summary>
/// Landed cost (spec §131-132): the additional charges of bringing a shipment in -- shipping, customs,
/// insurance, handling, service fees -- and how they are shared across the goods it brought, so the goods
/// are valued at what they really cost rather than at the supplier's price alone.
///
/// Shaped like <see cref="DiscountRuleSet"/>: a header bundling ordered <see cref="LandedCostCharge"/>s,
/// each with its own <see cref="LandedCostAllocationBasis"/>, plus the <see cref="LandedCostReceiptLine"/>s
/// they are spread over. It may span several goods receipts, because a freight or customs bill covers a
/// shipment, and a shipment is routinely received as more than one receipt (split purchase orders,
/// deliveries booked per order). The same receipt line may appear on several allocations over time -- the
/// freight bill and the customs assessment rarely arrive together -- and each adds to what came before.
///
/// Created as a Draft (anyone preparing it can see the per-line impact) and posted by someone with posting
/// rights, which is when stock value and the ledger change; posting is final. The allocation itself --
/// <see cref="ComputeShares"/> -- is pure and deterministic, so a posted allocation's shares can always be
/// recomputed from what it stores and will come out the same.
/// </summary>
public sealed class LandedCostAllocation : AuditableEntity
{
    /// <summary>The group company this landed cost allocation belongs to (spec §47); null in a single-company setup. Set when it is drafted; its entry posts to this company's books.</summary>
    public Guid? CompanyId { get; private set; }

    public string Number { get; private set; } = null!;

    public DateOnly AllocationDate { get; private set; }

    public string? Description { get; private set; }

    public LandedCostAllocationStatus Status { get; private set; } = LandedCostAllocationStatus.Draft;

    public Guid? JournalEntryId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public Guid? ReversalJournalEntryId { get; private set; }

    public DateTimeOffset? ReversedAt { get; private set; }

    private readonly List<LandedCostReceiptLine> _receiptLines = [];

    public IReadOnlyCollection<LandedCostReceiptLine> ReceiptLines => _receiptLines.AsReadOnly();

    private readonly List<LandedCostCharge> _charges = [];

    public IReadOnlyCollection<LandedCostCharge> Charges => _charges.AsReadOnly();

    public decimal ChargeTotal => _charges.Sum(c => c.Amount);

    public decimal TaxTotal => _charges.Sum(c => c.TaxAmount);

    /// <summary>What the charges cost the business in total -- the journal entry's size.</summary>
    public decimal CostTotal => _charges.Sum(c => c.CostAmount);

    public decimal InventoryCostTotal => _charges.Where(c => c.Treatment == LandedCostTreatment.InventoryCost).Sum(c => c.CostAmount);

    public decimal ExpenseTotal => _charges.Where(c => c.Treatment == LandedCostTreatment.Expense).Sum(c => c.CostAmount);

    private LandedCostAllocation()
    {
    }

    public static LandedCostAllocation Create(Func<Guid, string> numberFactory, DateOnly allocationDate, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        var allocation = new LandedCostAllocation
        {
            AllocationDate = allocationDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };

        var number = numberFactory(allocation.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Landed cost number is required.", nameof(numberFactory));

        allocation.Number = number.Trim();
        return allocation;
    }

    public LandedCostReceiptLine AddReceiptLine(
        Guid goodsReceiptId,
        Guid goodsReceiptLineId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        decimal? weightKg = null,
        decimal? volumeCubicMetres = null,
        decimal? customFactor = null)
    {
        EnsureDraft();

        if (_receiptLines.Any(l => l.GoodsReceiptLineId == goodsReceiptLineId))
            throw new ArgumentException("That receipt line is already on this landed cost.", nameof(goodsReceiptLineId));

        var line = LandedCostReceiptLine.Create(
            Id, goodsReceiptId, goodsReceiptLineId, itemId, warehouseId, quantity, unitCost, weightKg, volumeCubicMetres, customFactor);

        _receiptLines.Add(line);
        return line;
    }

    public LandedCostCharge AddCharge(
        LandedCostChargeType chargeType,
        LandedCostTreatment treatment,
        LandedCostAllocationBasis allocationBasis,
        LandedCostPayee payee,
        decimal amount,
        Guid? supplierId = null,
        string? reference = null,
        Guid? taxCodeId = null,
        decimal taxRate = 0m,
        bool isTaxRecoverable = true,
        Guid? expenseAccountId = null,
        DocumentCurrency? currency = null,
        decimal? documentAmount = null,
        RoundingRule? taxRounding = null)
    {
        EnsureDraft();

        var charge = LandedCostCharge.Create(
            Id, _charges.Count + 1, chargeType, treatment, allocationBasis, payee, amount, supplierId, reference,
            taxCodeId, taxRate, isTaxRecoverable, expenseAccountId, currency, documentAmount, taxRounding);

        _charges.Add(charge);
        return charge;
    }

    /// <summary>
    /// Shares every inventory-cost charge across the receipt lines in proportion to each line's measure
    /// under that charge's basis. Each share is rounded to 4 decimals and the rounding difference goes to
    /// the line with the largest measure (the first, on a tie) -- the same rule the Discount Engine uses to
    /// share an invoice discount -- so a charge's shares always add back to exactly what the charge costs.
    /// Expense charges are not allocated.
    /// </summary>
    /// <exception cref="InvalidOperationException">When a charge's basis has nothing to divide by: a line
    /// is missing the measure, or every line's measure is zero.</exception>
    public IReadOnlyList<LandedCostShare> ComputeShares(RoundingRule? rounding = null)
    {
        var lines = _receiptLines.ToList();
        var shares = new List<LandedCostShare>();

        foreach (var charge in _charges.Where(c => c.Treatment == LandedCostTreatment.InventoryCost).OrderBy(c => c.LineNumber))
        {
            if (lines.Count == 0)
                throw new InvalidOperationException("An inventory-cost charge needs at least one received line to be allocated to.");

            var measures = lines.Select(l => l.MeasureFor(charge.AllocationBasis)).ToArray();

            if (measures.Any(m => m is null))
            {
                throw new InvalidOperationException(
                    $"Charge {charge.LineNumber} is allocated by {charge.AllocationBasis}, which every received line must state.");
            }

            var amounts = Allocate(charge.CostAmount, measures.Select(m => m!.Value).ToArray(), charge, rounding);

            shares.AddRange(lines.Select((l, i) => new LandedCostShare(charge.Id, l.Id, amounts[i])));
        }

        return shares;
    }

    /// <summary>What each receipt line is allocated in total, across every inventory-cost charge.</summary>
    public IReadOnlyDictionary<Guid, decimal> AllocatedByLine(RoundingRule? rounding = null)
    {
        var shares = ComputeShares(rounding);

        return _receiptLines.ToDictionary(
            l => l.Id,
            l => shares.Where(s => s.ReceiptLineId == l.Id).Sum(s => s.Amount));
    }

    /// <summary>
    /// Records the posting. <paramref name="capitalizedByLine"/> says how much of each line's allocation went
    /// into stock still on hand -- a fact about the stock, which only the caller can see -- and the rest is
    /// recorded as having gone to consumption.
    /// </summary>
    public void Post(Guid journalEntryId, DateTimeOffset postedAt, IReadOnlyDictionary<Guid, decimal> capitalizedByLine, RoundingRule? shareRounding = null)
    {
        EnsureDraft();

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (_charges.Count == 0)
            throw new InvalidOperationException("A landed cost needs at least one charge to post.");

        var allocated = AllocatedByLine(shareRounding);

        foreach (var line in _receiptLines)
            line.RecordPosting(allocated[line.Id], capitalizedByLine.GetValueOrDefault(line.Id));

        JournalEntryId = journalEntryId;
        PostedAt = postedAt;
        Status = LandedCostAllocationStatus.Posted;
    }

    /// <summary>
    /// Records the reversing entry of a posted landed cost. Refused while a third-party invoice is linked to one of its
    /// charges: that invoice has cleared (or will clear) the accrual this would release, so it must be unlinked, cancelled
    /// or voided first.
    /// </summary>
    public void MarkReversed(Guid journalEntryId, DateTimeOffset reversedAt)
    {
        if (Status != LandedCostAllocationStatus.Posted)
            throw new InvalidOperationException($"Only a posted landed cost can be reversed; this one is {Status}.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (_charges.FirstOrDefault(c => c.PurchaseInvoiceId is not null) is { } linked)
            throw new InvalidOperationException($"Charge {linked.LineNumber} is linked to a supplier invoice; unlink, cancel or void that invoice first.");

        ReversalJournalEntryId = journalEntryId;
        ReversedAt = reversedAt;
        Status = LandedCostAllocationStatus.Reversed;
    }

    /// <summary>The charges a third party's invoice bills: this supplier's third-party charges not yet linked to an invoice.</summary>
    public IReadOnlyList<LandedCostCharge> OpenThirdPartyCharges(Guid supplierId) =>
        Status == LandedCostAllocationStatus.Posted
            ? _charges.Where(c => c.Payee == LandedCostPayee.ThirdParty && c.SupplierId == supplierId && c.PurchaseInvoiceId is null)
                .OrderBy(c => c.LineNumber).ToList()
            : [];

    /// <summary>
    /// Marks the supplier's open third-party charges as billed by <paramref name="purchaseInvoiceId"/>. Only charges
    /// billed in <paramref name="invoiceCurrencyCode"/> at exactly <paramref name="invoiceRate"/> qualify: the accrual was
    /// credited at the charge's rate, so an invoice at a different rate would leave a residual on the accrual, which is
    /// not booked anywhere. A charge with no currency of its own is in <paramref name="baseCurrencyCode"/>.
    /// </summary>
    public IReadOnlyList<LandedCostCharge> LinkThirdPartyInvoice(
        Guid supplierId, Guid purchaseInvoiceId, string invoiceCurrencyCode, string baseCurrencyCode, decimal invoiceRate)
    {
        var charges = OpenThirdPartyCharges(supplierId)
            .Where(c => (c.CurrencyCode ?? baseCurrencyCode) == invoiceCurrencyCode && c.ExchangeRate == invoiceRate)
            .ToList();

        if (charges.Count == 0)
            throw new InvalidOperationException(
                $"Landed cost {Number} has no posted third-party charge from this supplier in {invoiceCurrencyCode} at rate {invoiceRate} awaiting its invoice. " +
                "Enter the invoice at the rate the charge was recorded at.");

        foreach (var charge in charges)
            charge.LinkInvoice(purchaseInvoiceId);

        return charges;
    }

    /// <summary>Releases the charges an invoice was linked to -- the invoice was cancelled or voided, so the accrual is open again.</summary>
    public void UnlinkInvoice(Guid purchaseInvoiceId)
    {
        foreach (var charge in _charges.Where(c => c.PurchaseInvoiceId == purchaseInvoiceId))
            charge.UnlinkInvoice();
    }

    public void Cancel()
    {
        if (Status != LandedCostAllocationStatus.Draft)
            throw new InvalidOperationException($"Only a draft landed cost can be cancelled; this one is {Status}.");

        Status = LandedCostAllocationStatus.Cancelled;
    }

    private void EnsureDraft()
    {
        if (Status != LandedCostAllocationStatus.Draft)
            throw new InvalidOperationException($"A landed cost can only change while it is a Draft; this one is {Status}.");
    }

    private static decimal Round(decimal value, RoundingRule? rule) => rule is null ? Math.Round(value, 4) : rule.Round(value);

    private static decimal[] Allocate(decimal amount, decimal[] measures, LandedCostCharge charge, RoundingRule? rounding)
    {
        var total = measures.Sum();

        if (total <= 0)
        {
            throw new InvalidOperationException(
                $"Charge {charge.LineNumber} is allocated by {charge.AllocationBasis}, but the received lines' {charge.AllocationBasis.ToString().ToLowerInvariant()} adds up to zero.");
        }

        var shares = measures.Select(m => Round(amount * m / total, rounding)).ToArray();
        var largest = Array.IndexOf(measures, measures.Max());
        shares[largest] += amount - shares.Sum();
        return shares;
    }

    /// <summary>Which group company the landed cost allocation belongs to, or none.</summary>
    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }
}
