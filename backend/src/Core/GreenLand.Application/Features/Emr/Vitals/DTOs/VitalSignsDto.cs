namespace GreenLand.Application.Features.Emr.Vitals.DTOs;

public sealed record VitalSignsDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    DateTimeOffset RecordedAt,
    decimal? TemperatureCelsius,
    int? SystolicBloodPressure,
    int? DiastolicBloodPressure,
    int? HeartRate,
    int? RespiratoryRate,
    decimal? OxygenSaturation,
    decimal? WeightKg,
    decimal? HeightCm,
    decimal? Bmi,
    int? PainScore,
    decimal? BloodGlucose,
    string? ConsciousnessScore,
    string? Notes,
    Guid RecordedBy,
    IReadOnlyList<string> AbnormalFlags,
    Guid? ConsciousnessLevelItemId = null,
    string? RecordedByName = null);
