namespace GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;

public sealed record ExposureFollowUpTestDto(
    Guid Id,
    Guid ExposureIncidentId,
    string TestType,
    DateOnly TestDate,
    string? Result,
    string? Notes,
    DateTimeOffset RecordedAt,
    DateTimeOffset CreatedAt);
