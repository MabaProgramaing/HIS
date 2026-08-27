using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Integration.Queries.GetIntegrationDiagnostics;

public sealed record GetIntegrationDiagnosticsQuery
    : IQuery<Result<IntegrationDiagnosticsDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:integration:read";
}

public sealed record OutboxMessageSummaryDto(
    Guid EventId,
    string EventType,
    string AggregateType,
    Guid AggregateId,
    Guid CorrelationId,
    string Status,
    int AttemptCount,
    DateTimeOffset OccurredAt,
    DateTimeOffset? LastAttemptAt,
    string? Error);

public sealed record ExternalProcessReferenceSummaryDto(
    Guid Id,
    string InventoryEntityType,
    Guid InventoryEntityId,
    string ProcessCode,
    Guid? WorkflowInstanceId,
    string Status,
    DateTimeOffset LinkedAt,
    DateTimeOffset? OutcomeAt);

public sealed record IntegrationDiagnosticsDto(
    int PendingCount,
    int FailedCount,
    int PublishedCount,
    IReadOnlyList<OutboxMessageSummaryDto> RecentOutbox,
    IReadOnlyList<OutboxMessageSummaryDto> FailedOutbox,
    IReadOnlyList<ExternalProcessReferenceSummaryDto> ExternalProcessReferences);
