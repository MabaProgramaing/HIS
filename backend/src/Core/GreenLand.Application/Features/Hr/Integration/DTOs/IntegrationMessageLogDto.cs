namespace GreenLand.Application.Features.Hr.Integration.DTOs;

/// <summary>Read model for the Integration Hub screen (spec §137), now projected from the shared
/// transactional <c>OutboxMessage</c> table -- <c>SourceSystem</c> is always "HR" (this endpoint only
/// ever queries HR's own event types, see <c>IntegrationEventTypes.All</c>) and <c>TargetSystem</c> is
/// a display-only routing hint (<c>IntegrationEventTypes.DisplayTargetSystem</c>), not a real column.</summary>
public sealed record IntegrationMessageLogDto(
    Guid Id,
    string SourceSystem,
    string TargetSystem,
    string EventType,
    string Payload,
    string Status,
    int RetryCount,
    string? ErrorMessage,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc);
