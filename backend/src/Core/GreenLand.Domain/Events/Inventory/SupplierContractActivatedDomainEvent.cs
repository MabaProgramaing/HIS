using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when a supplier contract comes into force (spec §27.2, §36).</summary>
public sealed class SupplierContractActivatedDomainEvent(
    Guid contractId, string contractNumber, Guid supplierId, DateOnly effectiveFrom, DateOnly? effectiveTo)
    : IDomainEvent
{
    public Guid ContractId { get; } = contractId;

    public string ContractNumber { get; } = contractNumber;

    public Guid SupplierId { get; } = supplierId;

    public DateOnly EffectiveFrom { get; } = effectiveFrom;

    public DateOnly? EffectiveTo { get; } = effectiveTo;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
