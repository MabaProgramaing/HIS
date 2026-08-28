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
    /// <summary>Where the order sits in the pharmacy pipeline; null when pharmacy has no record of it.</summary>
    string? PharmacyStatus = null,
    /// <summary>Total quantity pharmacy has actually dispensed against this order.</summary>
    decimal? DispensedQuantity = null,
    /// <summary>Whether the medication has physically left the pharmacy -- the nurse's go/no-go signal.</summary>
    bool IsDispensed = false);
