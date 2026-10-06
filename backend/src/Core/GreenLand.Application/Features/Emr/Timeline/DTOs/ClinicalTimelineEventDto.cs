namespace GreenLand.Application.Features.Emr.Timeline.DTOs;

public sealed record ClinicalTimelineEventDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    string EventType,
    DateTimeOffset EventTime,
    string Summary,
    string? SummaryKey,
    string? SummaryParams,
    string SourceEntityType,
    Guid SourceEntityId,
    Guid? ProviderId,
    string? Facility,
    string? Department);
