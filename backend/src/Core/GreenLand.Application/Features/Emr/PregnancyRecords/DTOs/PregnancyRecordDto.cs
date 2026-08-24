namespace GreenLand.Application.Features.Emr.PregnancyRecords.DTOs;

public sealed record PregnancyRecordDto(
    Guid Id,
    Guid PatientId,
    DateOnly? LastMenstrualPeriodDate,
    DateOnly EstimatedDueDate,
    int Gravidity,
    int Parity,
    string Status,
    DateOnly? ConcludedDate,
    string? Outcome,
    string? Notes,
    DateTimeOffset CreatedAt);
