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
    string? Notes,
    // Where the order sits in the pharmacy pipeline; null when pharmacy has no record of it.
    string? PharmacyStatus = null,
    // Total quantity pharmacy has actually dispensed against this order.
    decimal? DispensedQuantity = null,
    // Whether the medication has physically left the pharmacy -- the nurse's go/no-go signal.
    bool IsDispensed = false,
    // The recorded administration this row supersedes (HIS-160); null for an original entry.
    Guid? CorrectsAdministrationId = null);
