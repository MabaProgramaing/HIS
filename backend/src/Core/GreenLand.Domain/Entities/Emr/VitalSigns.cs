using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One row per vitals-taking occasion (spec §21) -- a clinician records a set of readings
/// together, not one row per individual metric. Every measurement is individually nullable since
/// not every occasion records every metric. BMI is intentionally not stored here; it is computed
/// from WeightKg/HeightCm at read time (see VitalSignsDto) so a later correction to either input
/// can never leave a stale derived value behind.
/// </summary>
public sealed class VitalSigns : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public decimal? TemperatureCelsius { get; private set; }

    public int? SystolicBloodPressure { get; private set; }

    public int? DiastolicBloodPressure { get; private set; }

    public int? HeartRate { get; private set; }

    public int? RespiratoryRate { get; private set; }

    public decimal? OxygenSaturation { get; private set; }

    /// <summary>
    /// Whether the patient was breathing supplemental oxygen when these observations were taken.
    ///
    /// Null means nobody recorded it, which is not the same as "on air". NEWS2 adds 2 points for
    /// supplemental oxygen, so treating an unrecorded value as air would silently under-score every
    /// oxygen-dependent patient by two — often the difference between routine monitoring and an
    /// urgent clinical review. Unrecorded is reported as unscored instead.
    /// </summary>
    public bool? IsOnSupplementalOxygen { get; private set; }

    public decimal? WeightKg { get; private set; }

    public decimal? HeightCm { get; private set; }

    public int? PainScore { get; private set; }

    public decimal? BloodGlucose { get; private set; }

    /// <summary>Coded consciousness level ("consciousness-level" catalog, policy §16); <see cref="ConsciousnessScore"/> keeps the text snapshot.</summary>
    public Guid? ConsciousnessLevelItemId { get; private set; }

    public string? ConsciousnessScore { get; private set; }

    public string? Notes { get; private set; }

    public Guid RecordedBy { get; private set; }

    private VitalSigns()
    {
    }

    public static VitalSigns Create(
        Guid patientId,
        Guid encounterId,
        Guid recordedBy,
        DateTimeOffset recordedAt,
        decimal? temperatureCelsius = null,
        int? systolicBloodPressure = null,
        int? diastolicBloodPressure = null,
        int? heartRate = null,
        int? respiratoryRate = null,
        decimal? oxygenSaturation = null,
        decimal? weightKg = null,
        decimal? heightCm = null,
        int? painScore = null,
        decimal? bloodGlucose = null,
        string? consciousnessScore = null,
        string? notes = null,
        Guid? consciousnessLevelItemId = null,
        bool? isOnSupplementalOxygen = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (recordedBy == Guid.Empty)
            throw new ArgumentException("Recorder is required.", nameof(recordedBy));

        if (painScore is < 0 or > 10)
            throw new ArgumentException("Pain score must be between 0 and 10.", nameof(painScore));

        var vitalSigns = new VitalSigns
        {
            PatientId = patientId,
            EncounterId = encounterId,
            RecordedBy = recordedBy,
            RecordedAt = recordedAt,
            TemperatureCelsius = temperatureCelsius,
            SystolicBloodPressure = systolicBloodPressure,
            DiastolicBloodPressure = diastolicBloodPressure,
            HeartRate = heartRate,
            RespiratoryRate = respiratoryRate,
            OxygenSaturation = oxygenSaturation,
            IsOnSupplementalOxygen = isOnSupplementalOxygen,
            WeightKg = weightKg,
            HeightCm = heightCm,
            PainScore = painScore,
            BloodGlucose = bloodGlucose,
            ConsciousnessLevelItemId = consciousnessLevelItemId,
            ConsciousnessScore = string.IsNullOrWhiteSpace(consciousnessScore) ? null : consciousnessScore.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        vitalSigns.AddDomainEvent(new VitalSignsRecordedDomainEvent(vitalSigns.Id, vitalSigns.PatientId, vitalSigns.EncounterId));

        return vitalSigns;
    }

    public void UpdateReading(
        decimal? temperatureCelsius,
        int? systolicBloodPressure,
        int? diastolicBloodPressure,
        int? heartRate,
        int? respiratoryRate,
        decimal? oxygenSaturation,
        decimal? weightKg,
        decimal? heightCm,
        int? painScore,
        decimal? bloodGlucose,
        string? consciousnessScore,
        string? notes,
        bool? isOnSupplementalOxygen = null)
    {
        if (painScore is < 0 or > 10)
            throw new ArgumentException("Pain score must be between 0 and 10.", nameof(painScore));

        TemperatureCelsius = temperatureCelsius;
        SystolicBloodPressure = systolicBloodPressure;
        DiastolicBloodPressure = diastolicBloodPressure;
        HeartRate = heartRate;
        RespiratoryRate = respiratoryRate;
        OxygenSaturation = oxygenSaturation;
        IsOnSupplementalOxygen = isOnSupplementalOxygen;
        WeightKg = weightKg;
        HeightCm = heightCm;
        PainScore = painScore;
        BloodGlucose = bloodGlucose;
        ConsciousnessScore = string.IsNullOrWhiteSpace(consciousnessScore) ? null : consciousnessScore.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}
