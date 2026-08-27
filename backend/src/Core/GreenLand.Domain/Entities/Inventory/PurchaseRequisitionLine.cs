using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Line-level status independent of the header (spec §6.1).</summary>
public enum PurchaseRequisitionLineStatus
{
    Open = 1,
    Cancelled = 2,
    Reduced = 3,
    Substituted = 4,
    Split = 5,
}

/// <summary>Urgency of a single requested line (spec §6.1).</summary>
public enum PurchaseRequisitionLineUrgency
{
    Routine = 1,
    Urgent = 2,
    Emergency = 3,
}

/// <summary>
/// One requested item on a <see cref="PurchaseRequisition"/> (spec §6.1). Carries the demand facts a
/// buyer needs to source it: quantity + unit, required-by date, justification, urgency, spec notes,
/// a preferred supplier, and cost-centre / budget references. A line can be cancelled, reduced,
/// substituted, or split into child lines while the requisition is still open.
/// </summary>
public sealed class PurchaseRequisitionLine : AuditableEntity
{
    public Guid PurchaseRequisitionId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid RequestedUomId { get; private set; }

    public decimal? EstimatedUnitCost { get; private set; }

    public DateOnly? RequiredByDate { get; private set; }

    public string? Justification { get; private set; }

    public PurchaseRequisitionLineUrgency Urgency { get; private set; }

    public string? SpecNotes { get; private set; }

    public Guid? PreferredSupplierId { get; private set; }

    public string? CostCenterRef { get; private set; }

    public string? BudgetRef { get; private set; }

    public PurchaseRequisitionLineStatus LineStatus { get; private set; }

    /// <summary>When this line was created by splitting another, the id of that original line (spec §6.1).</summary>
    public Guid? ParentLineId { get; private set; }

    private PurchaseRequisitionLine()
    {
    }

    internal static PurchaseRequisitionLine Create(
        Guid itemId, decimal quantity, Guid requestedUomId, decimal? estimatedUnitCost,
        DateOnly? requiredByDate, string? justification, PurchaseRequisitionLineUrgency urgency,
        string? specNotes, Guid? preferredSupplierId, string? costCenterRef, string? budgetRef,
        Guid? parentLineId = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (requestedUomId == Guid.Empty)
            throw new ArgumentException("Requested unit of measure is required.", nameof(requestedUomId));

        if (quantity <= 0)
            throw new ArgumentException("Requested quantity must be positive.", nameof(quantity));

        if (estimatedUnitCost is < 0)
            throw new ArgumentException("Estimated unit cost cannot be negative.", nameof(estimatedUnitCost));

        return new PurchaseRequisitionLine
        {
            ItemId = itemId,
            Quantity = quantity,
            RequestedUomId = requestedUomId,
            EstimatedUnitCost = estimatedUnitCost,
            RequiredByDate = requiredByDate,
            Justification = Trim(justification),
            Urgency = urgency,
            SpecNotes = Trim(specNotes),
            PreferredSupplierId = preferredSupplierId,
            CostCenterRef = Trim(costCenterRef),
            BudgetRef = Trim(budgetRef),
            LineStatus = PurchaseRequisitionLineStatus.Open,
            ParentLineId = parentLineId,
        };
    }

    internal decimal EstimatedLineTotal => (EstimatedUnitCost ?? 0m) * Quantity;

    internal void Cancel()
    {
        EnsureOpen();
        LineStatus = PurchaseRequisitionLineStatus.Cancelled;
    }

    internal void Reduce(decimal newQuantity)
    {
        EnsureOpen();
        if (newQuantity <= 0 || newQuantity >= Quantity)
            throw new ArgumentException("A reduced quantity must be greater than zero and less than the current quantity.", nameof(newQuantity));

        Quantity = newQuantity;
        LineStatus = PurchaseRequisitionLineStatus.Reduced;
    }

    internal void MarkSubstituted() { EnsureOpen(); LineStatus = PurchaseRequisitionLineStatus.Substituted; }

    internal void MarkSplit() { EnsureOpen(); LineStatus = PurchaseRequisitionLineStatus.Split; }

    private void EnsureOpen()
    {
        if (LineStatus != PurchaseRequisitionLineStatus.Open)
            throw new InvalidOperationException($"Line is {LineStatus}; only an open line can be changed.");
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
