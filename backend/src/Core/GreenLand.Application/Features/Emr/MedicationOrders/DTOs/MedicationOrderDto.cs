namespace GreenLand.Application.Features.Emr.MedicationOrders.DTOs;

public sealed record MedicationOrderDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    string MedicationName,
    string? GenericName,
    string? Brand,
    string? Strength,
    string Dose,
    string Route,
    string Frequency,
    string? Duration,
    string? Timing,
    DateOnly StartDate,
    DateOnly? EndDate,
    string? Indication,
    Guid PrescriberId,
    string? PrescriberName,
    string Status,
    string Source,
    string? Instructions,
    string? DiscontinuationReason);
