using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>The platform's outcome fact (spec §39 Workflow.Completed): source modules subscribe to apply their own final transition.</summary>
public sealed class WorkflowInstanceCompletedDomainEvent(
    Guid workflowInstanceId, string definitionCode, string sourceModule, string sourceEntityType, string sourceEntityId) : IDomainEvent
{
    public Guid WorkflowInstanceId { get; } = workflowInstanceId;

    public string DefinitionCode { get; } = definitionCode;

    public string SourceModule { get; } = sourceModule;

    public string SourceEntityType { get; } = sourceEntityType;

    public string SourceEntityId { get; } = sourceEntityId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
