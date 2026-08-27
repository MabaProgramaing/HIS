using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class WorkflowInstanceRejectedDomainEvent(
    Guid workflowInstanceId, string definitionCode, string sourceModule, string sourceEntityType, string sourceEntityId, string? reason) : IDomainEvent
{
    public Guid WorkflowInstanceId { get; } = workflowInstanceId;

    public string DefinitionCode { get; } = definitionCode;

    public string SourceModule { get; } = sourceModule;

    public string SourceEntityType { get; } = sourceEntityType;

    public string SourceEntityId { get; } = sourceEntityId;

    public string? Reason { get; } = reason;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
