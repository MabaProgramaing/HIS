namespace GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;

public sealed record MedicationAdministrationDto(
    Guid Id,
    Guid PatientId,
    Guid MedicationOrderId,
    string MedicationName,
    string? Dose,
    string? Route,
    DateTimeOffset ScheduledAt,
    DateTimeOffset? AdministeredAt,
    Guid? AdministeredBy,
    string Status,
    Guid? NotGivenReasonItemId,
    string? NotGivenReason,
    string? Notes);
