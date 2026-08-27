namespace GreenLand.Application.Features.Hr.Integration.DTOs;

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
