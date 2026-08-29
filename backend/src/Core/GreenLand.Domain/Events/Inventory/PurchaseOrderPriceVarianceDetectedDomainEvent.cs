using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// A purchase order line was priced away from the supplier contract in force (spec §27.3, §43
/// "Supplier Contract Variance"). Carries the contract reference and both prices so whoever reviews
/// it can see the decision without having to reconstruct it -- and so the record survives the
/// contract being repriced afterwards.
/// </summary>
public sealed class PurchaseOrderPriceVarianceDetectedDomainEvent(
    Guid purchaseOrderId,
    string purchaseOrderNumber,
    Guid purchaseOrderLineId,
    Guid itemId,
    Guid supplierId,
    Guid contractId,
    string contractNumber,
    decimal contractPrice,
    decimal orderedPrice,
    decimal variancePercent)
    : IDomainEvent
{
    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public string PurchaseOrderNumber { get; } = purchaseOrderNumber;

    public Guid PurchaseOrderLineId { get; } = purchaseOrderLineId;

    public Guid ItemId { get; } = itemId;

    public Guid SupplierId { get; } = supplierId;

    public Guid ContractId { get; } = contractId;

    public string ContractNumber { get; } = contractNumber;

    public decimal ContractPrice { get; } = contractPrice;

    public decimal OrderedPrice { get; } = orderedPrice;

    /// <summary>Positive means the order is paying over the contract.</summary>
    public decimal VariancePercent { get; } = variancePercent;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
