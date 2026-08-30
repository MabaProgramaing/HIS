namespace GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;

/// <summary>
/// A scheduled dose that is due or already late, with the patient identity and location the nurse
/// needs to act on it (Master EMR Spec §34, §58).
/// </summary>
public sealed record DueMedicationWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string MedicationName,
    string? Dose,
    string? Route,
    DateTimeOffset ScheduledAt,
    bool IsOverdue,
    string? WardName,
    string? RoomCode,
    string? BedCode);
