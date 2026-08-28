using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when material demand is worked out for a planned procedure (spec §10.3, §36). Carries the
/// shortage count because that is the number anyone downstream acts on — a demand calculation that
/// found everything in stock needs no follow-up.
/// </summary>
public sealed class ProcedureMaterialDemandCalculatedDomainEvent(
    Guid procedureTemplateId,
    string procedureCode,
    int templateVersionNumber,
    Guid warehouseId,
    int lineCount,
    int shortageCount) : IDomainEvent
{
    public Guid ProcedureTemplateId { get; } = procedureTemplateId;

    public string ProcedureCode { get; } = procedureCode;

    public int TemplateVersionNumber { get; } = templateVersionNumber;

    public Guid WarehouseId { get; } = warehouseId;

    public int LineCount { get; } = lineCount;

    public int ShortageCount { get; } = shortageCount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a procedure's materials are actually held (spec §10.3). Distinct from the demand
/// calculation: knowing what a case needs commits nothing, whereas reserving it takes the stock out
/// of everyone else's reach.
/// </summary>
public sealed class ProcedureMaterialsReservedDomainEvent(
    Guid procedureTemplateId,
    string procedureCode,
    Guid? procedureReferenceId,
    Guid warehouseId,
    int reservedLineCount,
    decimal totalReservedQuantity) : IDomainEvent
{
    public Guid ProcedureTemplateId { get; } = procedureTemplateId;

    public string ProcedureCode { get; } = procedureCode;

    /// <summary>The scheduled case this stock is held for, when one was named.</summary>
    public Guid? ProcedureReferenceId { get; } = procedureReferenceId;

    public Guid WarehouseId { get; } = warehouseId;

    public int ReservedLineCount { get; } = reservedLineCount;

    public decimal TotalReservedQuantity { get; } = totalReservedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
