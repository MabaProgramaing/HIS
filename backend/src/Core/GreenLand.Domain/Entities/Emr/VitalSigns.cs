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
    public const int MaxReasonLength = 300;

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

    /// <summary>The reading this one corrects (it was marked entered in error when this one was recorded).</summary>
    public Guid? CorrectsVitalSignsId { get; private set; }

    /// <summary>Set when the reading was marked entered in error; it no longer counts anywhere.</summary>
    public DateTimeOffset? EnteredInErrorAt { get; private set; }

    public Guid? EnteredInErrorBy { get; private set; }

    /// <summary>Coded reason ("reason-entered-in-error" catalog); <see cref="EnteredInErrorReason"/> keeps the text snapshot.</summary>
    public Guid? EnteredInErrorReasonItemId { get; private set; }

    public string? EnteredInErrorReason { get; private set; }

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

    /// <summary>
    /// Marks the reading as entered in error -- wrong patient, a mistyped value, a duplicate. The row is
    /// never rewritten or deleted: it stays in the chart, struck through with its coded reason, and drops
    /// out of everything that acts on vitals (latest values, early-warning scores, growth charts, weights
    /// used for dosing). Signed observations are corrected the way the eMAR and lab results are: a new
    /// row that says what it replaces (<see cref="CreateCorrection"/>), never an edit in place.
    /// </summary>
    public void MarkEnteredInError(Guid by, DateTimeOffset at, Guid reasonItemId, string reason)
    {
        if (EnteredInErrorAt is not null)
            throw new InvalidOperationException("This reading is already marked as entered in error.");

        if (by == Guid.Empty)
            throw new ArgumentException("The clinician is required.", nameof(by));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        var text = reason.Trim();
        EnteredInErrorAt = at;
        EnteredInErrorBy = by;
        EnteredInErrorReasonItemId = reasonItemId;
        EnteredInErrorReason = text.Length > MaxReasonLength ? text[..MaxReasonLength] : text;
    }

    /// <summary>
    /// The corrected reading that replaces this one: same patient, visit and observation time, new values,
    /// recorded by whoever corrects it. The caller marks this row entered in error in the same save.
    /// </summary>
    public VitalSigns CreateCorrection(
        Guid recordedBy,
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
        Guid? consciousnessLevelItemId,
        bool? isOnSupplementalOxygen)
    {
        if (EnteredInErrorAt is not null)
            throw new InvalidOperationException("A reading entered in error cannot be corrected; correct its replacement instead.");

        var correction = Create(
            PatientId, EncounterId, recordedBy, RecordedAt, temperatureCelsius, systolicBloodPressure, diastolicBloodPressure,
            heartRate, respiratoryRate, oxygenSaturation, weightKg, heightCm, painScore, bloodGlucose, consciousnessScore, notes,
            consciousnessLevelItemId, isOnSupplementalOxygen);
        correction.CorrectsVitalSignsId = Id;
        return correction;
    }
}
