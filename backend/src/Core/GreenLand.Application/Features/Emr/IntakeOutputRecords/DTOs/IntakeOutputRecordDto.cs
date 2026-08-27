namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.DTOs;

public sealed record IntakeOutputRecordDto(
    Guid Id, Guid PatientId, Guid EncounterId, string Type, string Category, decimal AmountMl, DateTimeOffset RecordedAt, Guid RecordedBy, string? Notes, Guid? CategoryItemId = null);

public sealed record IntakeOutputTotalsDto(decimal TotalIntakeMl, decimal TotalOutputMl, decimal NetBalanceMl);
