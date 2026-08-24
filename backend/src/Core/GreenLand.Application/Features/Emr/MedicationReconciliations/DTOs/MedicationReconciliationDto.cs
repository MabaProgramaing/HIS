namespace GreenLand.Application.Features.Emr.MedicationReconciliations.DTOs;

public sealed record MedicationReconciliationDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    Guid MedicationOrderId,
    string TransitionType,
    string Classification,
    string? Notes,
    Guid PerformedBy,
    DateTimeOffset PerformedAt);
