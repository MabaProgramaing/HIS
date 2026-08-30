using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

public enum LaborStatus
{
    Active = 1,
    Delivered = 2,
    Cancelled = 3,
}

public enum LiquorState
{
    MembranesIntact = 1,
    Clear = 2,
    MeconiumStained = 3,
    BloodStained = 4,
    Absent = 5,
}

public enum DeliveryMode
{
    SpontaneousVaginal = 1,
    VacuumAssisted = 2,
    ForcepsAssisted = 3,
    ElectiveCaesarean = 4,
    EmergencyCaesarean = 5,
    VaginalBreech = 6,
}

public enum PerineumOutcome
{
    Intact = 1,
    FirstDegreeTear = 2,
    SecondDegreeTear = 3,
    ThirdDegreeTear = 4,
    FourthDegreeTear = 5,
    Episiotomy = 6,
}

public enum BirthOutcome
{
    LiveBirth = 1,
    Stillbirth = 2,
}

public enum NewbornSex
{
    Male = 1,
    Female = 2,
}

/// <summary>
/// One episode of labor under a pregnancy (spec §67 remainder: the partograph and delivery
/// workspace). The record anchors the observation series; it closes by delivery or by
/// cancellation (false labour, transfer out), never silently.
/// </summary>
public sealed class LaborRecord : AuditableEntity
{
    public Guid PregnancyRecordId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? MembranesRupturedAt { get; private set; }

    public LaborStatus Status { get; private set; }

    public string? CancelledReason { get; private set; }

    private LaborRecord()
    {
    }

    public static LaborRecord Create(Guid pregnancyRecordId, Guid patientId, DateTimeOffset startedAt, DateTimeOffset? membranesRupturedAt)
    {
        if (pregnancyRecordId == Guid.Empty)
            throw new ArgumentException("Pregnancy record is required.", nameof(pregnancyRecordId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (membranesRupturedAt.HasValue && membranesRupturedAt.Value > startedAt.AddHours(24))
            throw new ArgumentException("Membrane rupture cannot be more than a day after labour monitoring starts.", nameof(membranesRupturedAt));

        var record = new LaborRecord
        {
            PregnancyRecordId = pregnancyRecordId,
            PatientId = patientId,
            StartedAt = startedAt,
            MembranesRupturedAt = membranesRupturedAt,
            Status = LaborStatus.Active,
        };

        record.AddDomainEvent(new LaborStartedDomainEvent(record.Id, record.PatientId, record.PregnancyRecordId, startedAt));

        return record;
    }

    public void RecordMembraneRupture(DateTimeOffset rupturedAt)
    {
        EnsureActive();

        if (MembranesRupturedAt.HasValue)
            throw new InvalidOperationException("Membrane rupture is already recorded for this labour.");

        MembranesRupturedAt = rupturedAt;
    }

    public void MarkDelivered()
    {
        EnsureActive();
        Status = LaborStatus.Delivered;
    }

    public void Cancel(string reason)
    {
        EnsureActive();

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Cancelling a labour record needs a reason (false labour, transfer, ...).", nameof(reason));

        Status = LaborStatus.Cancelled;
        CancelledReason = reason.Trim();
    }

    private void EnsureActive()
    {
        if (Status != LaborStatus.Active)
            throw new InvalidOperationException($"This labour record is already {Status}.");
    }
}

/// <summary>
/// One partograph row: whatever was examined at that time. Every field is optional but the row
/// must carry at least one clinical value -- an empty examination is not an examination.
/// </summary>
public sealed class LaborObservation : AuditableEntity
{
    public Guid LaborRecordId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset ObservedAt { get; private set; }

    public int? CervicalDilationCm { get; private set; }

    public int? DescentFifthsPalpable { get; private set; }

    public int? FetalHeartRate { get; private set; }

    public int? ContractionsPerTenMinutes { get; private set; }

    public int? ContractionDurationSeconds { get; private set; }

    public LiquorState? Liquor { get; private set; }

    public int? MouldingGrade { get; private set; }

    public int? MaternalPulse { get; private set; }

    public int? MaternalSystolicBp { get; private set; }

    public int? MaternalDiastolicBp { get; private set; }

    public decimal? MaternalTemperatureCelsius { get; private set; }

    public string? Notes { get; private set; }

    public Guid RecordedBy { get; private set; }

    private LaborObservation()
    {
    }

    public static LaborObservation Create(
        Guid laborRecordId,
        Guid patientId,
        DateTimeOffset observedAt,
        Guid recordedBy,
        int? cervicalDilationCm = null,
        int? descentFifthsPalpable = null,
        int? fetalHeartRate = null,
        int? contractionsPerTenMinutes = null,
        int? contractionDurationSeconds = null,
        LiquorState? liquor = null,
        int? mouldingGrade = null,
        int? maternalPulse = null,
        int? maternalSystolicBp = null,
        int? maternalDiastolicBp = null,
        decimal? maternalTemperatureCelsius = null,
        string? notes = null)
    {
        if (laborRecordId == Guid.Empty)
            throw new ArgumentException("Labour record is required.", nameof(laborRecordId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (recordedBy == Guid.Empty)
            throw new ArgumentException("The recording clinician is required.", nameof(recordedBy));

        var hasClinicalValue = cervicalDilationCm.HasValue || descentFifthsPalpable.HasValue || fetalHeartRate.HasValue
            || contractionsPerTenMinutes.HasValue || contractionDurationSeconds.HasValue || liquor.HasValue
            || mouldingGrade.HasValue || maternalPulse.HasValue || maternalSystolicBp.HasValue
            || maternalDiastolicBp.HasValue || maternalTemperatureCelsius.HasValue;

        if (!hasClinicalValue)
            throw new ArgumentException("A partograph entry must record at least one clinical value.");

        ValidateRange(cervicalDilationCm, 0, 10, "Cervical dilation");
        ValidateRange(descentFifthsPalpable, 0, 5, "Descent (fifths palpable)");
        ValidateRange(fetalHeartRate, 40, 250, "Fetal heart rate");
        ValidateRange(contractionsPerTenMinutes, 0, 10, "Contractions per 10 minutes");
        ValidateRange(contractionDurationSeconds, 0, 600, "Contraction duration");
        ValidateRange(mouldingGrade, 0, 3, "Moulding grade");
        ValidateRange(maternalPulse, 20, 250, "Maternal pulse");
        ValidateRange(maternalSystolicBp, 40, 300, "Systolic blood pressure");
        ValidateRange(maternalDiastolicBp, 20, 200, "Diastolic blood pressure");

        if (maternalTemperatureCelsius is < 30m or > 45m)
            throw new ArgumentException("Maternal temperature must be between 30 and 45 °C.");

        return new LaborObservation
        {
            LaborRecordId = laborRecordId,
            PatientId = patientId,
            ObservedAt = observedAt,
            RecordedBy = recordedBy,
            CervicalDilationCm = cervicalDilationCm,
            DescentFifthsPalpable = descentFifthsPalpable,
            FetalHeartRate = fetalHeartRate,
            ContractionsPerTenMinutes = contractionsPerTenMinutes,
            ContractionDurationSeconds = contractionDurationSeconds,
            Liquor = liquor,
            MouldingGrade = mouldingGrade,
            MaternalPulse = maternalPulse,
            MaternalSystolicBp = maternalSystolicBp,
            MaternalDiastolicBp = maternalDiastolicBp,
            MaternalTemperatureCelsius = maternalTemperatureCelsius,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    private static void ValidateRange(int? value, int min, int max, string label)
    {
        if (value.HasValue && (value.Value < min || value.Value > max))
            throw new ArgumentException($"{label} must be between {min} and {max}.");
    }
}

/// <summary>
/// How the labour concluded. One delivery per labour record; the newborns hang off it so twins
/// and higher multiples are first-class rows, not a free-text remark.
/// </summary>
public sealed class DeliveryRecord : AuditableEntity
{
    public Guid LaborRecordId { get; private set; }

    public Guid PregnancyRecordId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset DeliveredAt { get; private set; }

    public DeliveryMode Mode { get; private set; }

    public PerineumOutcome Perineum { get; private set; }

    public bool? PlacentaComplete { get; private set; }

    public int? EstimatedBloodLossMl { get; private set; }

    public Guid AttendedBy { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<NewbornRecord> _newborns = [];

    public IReadOnlyCollection<NewbornRecord> Newborns => _newborns.AsReadOnly();

    private DeliveryRecord()
    {
    }

    public static DeliveryRecord Create(
        Guid laborRecordId,
        Guid pregnancyRecordId,
        Guid patientId,
        DateTimeOffset deliveredAt,
        DeliveryMode mode,
        PerineumOutcome perineum,
        Guid attendedBy,
        bool? placentaComplete = null,
        int? estimatedBloodLossMl = null,
        string? notes = null)
    {
        if (laborRecordId == Guid.Empty)
            throw new ArgumentException("Labour record is required.", nameof(laborRecordId));

        if (pregnancyRecordId == Guid.Empty)
            throw new ArgumentException("Pregnancy record is required.", nameof(pregnancyRecordId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (attendedBy == Guid.Empty)
            throw new ArgumentException("The attending clinician is required.", nameof(attendedBy));

        if (estimatedBloodLossMl is < 0 or > 10000)
            throw new ArgumentException("Estimated blood loss must be between 0 and 10000 mL.", nameof(estimatedBloodLossMl));

        var record = new DeliveryRecord
        {
            LaborRecordId = laborRecordId,
            PregnancyRecordId = pregnancyRecordId,
            PatientId = patientId,
            DeliveredAt = deliveredAt,
            Mode = mode,
            Perineum = perineum,
            AttendedBy = attendedBy,
            PlacentaComplete = placentaComplete,
            EstimatedBloodLossMl = estimatedBloodLossMl,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        record.AddDomainEvent(new DeliveryRecordedDomainEvent(record.Id, record.PatientId, record.PregnancyRecordId, deliveredAt, mode));

        return record;
    }

    public NewbornRecord AddNewborn(
        NewbornSex sex,
        BirthOutcome outcome,
        int? birthWeightGrams,
        int? apgarAt1Minute,
        int? apgarAt5Minutes,
        int? apgarAt10Minutes,
        bool resuscitationRequired,
        string? notes)
    {
        var newborn = NewbornRecord.Create(
            Id, _newborns.Count + 1, sex, outcome, birthWeightGrams,
            apgarAt1Minute, apgarAt5Minutes, apgarAt10Minutes, resuscitationRequired, notes);

        _newborns.Add(newborn);
        return newborn;
    }
}

/// <summary>One baby of a delivery: outcome, weight and Apgar scores as numbers, never prose.</summary>
public sealed class NewbornRecord : AuditableEntity
{
    public Guid DeliveryRecordId { get; private set; }

    public int BirthOrder { get; private set; }

    public NewbornSex Sex { get; private set; }

    public BirthOutcome Outcome { get; private set; }

    public int? BirthWeightGrams { get; private set; }

    public int? ApgarAt1Minute { get; private set; }

    public int? ApgarAt5Minutes { get; private set; }

    public int? ApgarAt10Minutes { get; private set; }

    public bool ResuscitationRequired { get; private set; }

    public Guid? NewbornPatientId { get; private set; }

    public string? Notes { get; private set; }

    private NewbornRecord()
    {
    }

    internal static NewbornRecord Create(
        Guid deliveryRecordId,
        int birthOrder,
        NewbornSex sex,
        BirthOutcome outcome,
        int? birthWeightGrams,
        int? apgarAt1Minute,
        int? apgarAt5Minutes,
        int? apgarAt10Minutes,
        bool resuscitationRequired,
        string? notes)
    {
        if (birthWeightGrams is < 100 or > 9999)
            throw new ArgumentException("Birth weight must be between 100 and 9999 grams.", nameof(birthWeightGrams));

        ValidateApgar(apgarAt1Minute, "1 minute");
        ValidateApgar(apgarAt5Minutes, "5 minutes");
        ValidateApgar(apgarAt10Minutes, "10 minutes");

        if (outcome == BirthOutcome.Stillbirth && (apgarAt1Minute > 0 || apgarAt5Minutes > 0 || apgarAt10Minutes > 0))
            throw new ArgumentException("A stillbirth cannot carry a positive Apgar score.");

        return new NewbornRecord
        {
            DeliveryRecordId = deliveryRecordId,
            BirthOrder = birthOrder,
            Sex = sex,
            Outcome = outcome,
            BirthWeightGrams = birthWeightGrams,
            ApgarAt1Minute = apgarAt1Minute,
            ApgarAt5Minutes = apgarAt5Minutes,
            ApgarAt10Minutes = apgarAt10Minutes,
            ResuscitationRequired = resuscitationRequired,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void LinkNewbornChart(Guid newbornPatientId)
    {
        if (newbornPatientId == Guid.Empty)
            throw new ArgumentException("A patient chart is required to link.", nameof(newbornPatientId));

        if (NewbornPatientId.HasValue)
            throw new InvalidOperationException("This newborn is already linked to a patient chart.");

        NewbornPatientId = newbornPatientId;
    }

    private static void ValidateApgar(int? score, string atLabel)
    {
        if (score is < 0 or > 10)
            throw new ArgumentException($"The Apgar score at {atLabel} must be between 0 and 10.");
    }
}
