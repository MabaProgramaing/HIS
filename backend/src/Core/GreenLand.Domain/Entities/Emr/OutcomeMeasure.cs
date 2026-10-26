using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One administration of a standardized outcome measure (<see cref="OutcomeInstruments"/>): every item's answer,
/// the scored total and its interpretation band as they were at the time, against the instrument version used.
/// Tied to the admission it was taken in, so a rehabilitation episode compares its admission and discharge
/// scores. Never edited: a wrong one is marked entered in error and taken again.
/// </summary>
public sealed class OutcomeMeasure : AuditableEntity
{
    public const int MaxNotesLength = 2000;
    public const int MaxReasonLength = 300;

    private readonly List<OutcomeMeasureResponse> _responses = [];

    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>The admission (rehabilitation episode) it was taken in; null outside an admission.</summary>
    public Guid? AdmissionId { get; private set; }

    /// <summary>The follow-up it was taken at (a follow-up can ask for outcome measures); null otherwise.</summary>
    public Guid? FollowUpId { get; private set; }

    public string InstrumentCode { get; private set; } = null!;

    public int InstrumentVersion { get; private set; }

    public OutcomeTimepoint Timepoint { get; private set; }

    /// <summary>The scored total (a timed test's mean seconds); null for a profile instrument, which has none.</summary>
    public decimal? Total { get; private set; }

    public string? BandCode { get; private set; }

    /// <summary>The unscored choice recorded with the whole measure (TUG: the walking aid).</summary>
    public string? ContextCode { get; private set; }

    public string? Notes { get; private set; }

    public Guid AssessedBy { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }

    public DateTimeOffset? EnteredInErrorAt { get; private set; }

    public Guid? EnteredInErrorBy { get; private set; }

    public Guid? EnteredInErrorReasonItemId { get; private set; }

    public string? EnteredInErrorReason { get; private set; }

    public IReadOnlyCollection<OutcomeMeasureResponse> Responses => _responses.AsReadOnly();

    private OutcomeMeasure()
    {
    }

    /// <summary>Scores the answers against the instrument; throws when they are incomplete or not the instrument's.</summary>
    public static OutcomeMeasure Record(
        Guid patientId,
        OutcomeInstrument instrument,
        OutcomeTimepoint timepoint,
        IReadOnlyCollection<OutcomeResponse> responses,
        Guid assessedBy,
        DateTimeOffset assessedAt,
        Guid? encounterId = null,
        Guid? admissionId = null,
        string? context = null,
        string? notes = null,
        Guid? followUpId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (assessedBy == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessedBy));

        if (!Enum.IsDefined(timepoint))
            throw new ArgumentOutOfRangeException(nameof(timepoint));

        if (followUpId is not null && timepoint != OutcomeTimepoint.FollowUp)
            throw new ArgumentException("A measure taken at a follow-up is recorded at the follow-up timepoint.", nameof(timepoint));

        if (notes is { Length: > MaxNotesLength })
            throw new ArgumentException($"Notes are at most {MaxNotesLength} characters.", nameof(notes));

        var result = OutcomeInstruments.Score(instrument, responses, context);

        var measure = new OutcomeMeasure
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AdmissionId = admissionId,
            FollowUpId = followUpId,
            InstrumentCode = instrument.Code,
            InstrumentVersion = instrument.Version,
            Timepoint = timepoint,
            Total = result.Total,
            BandCode = result.Band?.Code,
            ContextCode = context,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            AssessedBy = assessedBy,
            AssessedAt = assessedAt,
        };

        measure._responses.AddRange(responses.Select(r => OutcomeMeasureResponse.Create(measure.Id, r.ItemCode, r.Value, r.Mode)));
        measure.AddDomainEvent(new OutcomeMeasureRecordedDomainEvent(measure.Id, patientId, instrument.ShortName, result.Total, encounterId, responses.Count));
        return measure;
    }

    public bool IsEnteredInError => EnteredInErrorAt is not null;

    public void MarkEnteredInError(Guid by, DateTimeOffset at, Guid reasonItemId, string reason)
    {
        if (IsEnteredInError)
            throw new InvalidOperationException("This outcome measure is already marked entered in error.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        EnteredInErrorAt = at;
        EnteredInErrorBy = by;
        EnteredInErrorReasonItemId = reasonItemId;
        EnteredInErrorReason = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason;
    }
}

/// <summary>One item's answer within an <see cref="OutcomeMeasure"/>.</summary>
public sealed class OutcomeMeasureResponse : AuditableEntity
{
    public Guid OutcomeMeasureId { get; private set; }

    public string ItemCode { get; private set; } = null!;

    public decimal Value { get; private set; }

    public string? Mode { get; private set; }

    private OutcomeMeasureResponse()
    {
    }

    internal static OutcomeMeasureResponse Create(Guid outcomeMeasureId, string itemCode, decimal value, string? mode) =>
        new() { OutcomeMeasureId = outcomeMeasureId, ItemCode = itemCode, Value = value, Mode = mode };
}

/// <summary>
/// Whether an instrument is offered. Without a row an instrument is on unless it requires a licence
/// (<see cref="OutcomeInstrument.DefaultActive"/>).
/// </summary>
public sealed class OutcomeInstrumentSetting : AuditableEntity
{
    public string InstrumentCode { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private OutcomeInstrumentSetting()
    {
    }

    public static OutcomeInstrumentSetting Create(string instrumentCode, bool isActive) =>
        new() { InstrumentCode = instrumentCode, IsActive = isActive };

    public void SetActive(bool isActive) => IsActive = isActive;
}
