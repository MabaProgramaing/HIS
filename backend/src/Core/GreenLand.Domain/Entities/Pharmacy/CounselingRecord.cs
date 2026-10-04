using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What happened when the pharmacist tried to counsel (spec §31).</summary>
public enum CounselingStatus
{
    /// <summary>The counselling happened.</summary>
    Done = 1,

    /// <summary>The patient declined it. A reason is required -- "refused" with no reason is not a record of anything.</summary>
    Refused = 2,

    /// <summary>It could not happen: no interpreter, the patient was unconscious, a courier collected. Also reasoned.</summary>
    Unable = 3,
}

/// <summary>Which language the counselling was given in (spec §13, §31).</summary>
public enum CounselingLanguage
{
    English = 1,
    Arabic = 2,

    /// <summary>Through an interpreter, in a language this system does not itself speak.</summary>
    Interpreted = 3,
}

/// <summary>
/// One counselling episode against one dispense (spec §31). The topics covered are coded rather than
/// written out, because the question this record answers years later is "was the inhaler technique
/// actually shown", and a paragraph of prose cannot be counted, audited or reported on.
///
/// A refusal and an inability are first-class outcomes rather than an absence of a record. The
/// absence of a record means nobody tried; a refusal means somebody did and the patient said no, and
/// those two are not the same fact.
/// </summary>
public sealed class CounselingRecord : AuditableEntity
{
    private readonly List<CounselingTopicCovered> _topics = [];

    public Guid DispenseId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid PharmacistUserId { get; private set; }

    public CounselingStatus Status { get; private set; }

    public CounselingLanguage Language { get; private set; }

    /// <summary>Why it was refused or could not happen, from the coded list. Null only when it was done.</summary>
    public Guid? ReasonItemId { get; private set; }

    public DateTimeOffset CounseledAt { get; private set; }

    /// <summary>
    /// The exact leaflet version handed over (spec §31; HIS-119). Null when none was — which is a
    /// real and common case (a refusal, a language with no leaflet) and is why this is nullable rather
    /// than required. What it is not is <b>unknowable</b>: the selection says plainly when there is no
    /// leaflet to hand over, so a null here means "none", never "nobody looked".
    /// </summary>
    public Guid? PatientLeafletVersionId { get; private set; }

    /// <summary>Genuine narrative: what the patient asked, what worried them. Not a substitute for the topics.</summary>
    public string? Notes { get; private set; }

    /// <summary>Read-side navigation; topics are written through <see cref="Cover"/>.</summary>
    public IReadOnlyCollection<CounselingTopicCovered> Topics => _topics.AsReadOnly();

    private CounselingRecord()
    {
    }

    public static CounselingRecord Create(
        Guid dispenseId,
        Guid patientId,
        Guid pharmacistUserId,
        CounselingStatus status,
        CounselingLanguage language,
        DateTimeOffset counseledAt,
        Guid? reasonItemId = null,
        string? notes = null,
        Guid? patientLeafletVersionId = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (pharmacistUserId == Guid.Empty)
            throw new ArgumentException("A pharmacist is required.", nameof(pharmacistUserId));

        if (status is not CounselingStatus.Done && reasonItemId is null)
            throw new ArgumentException("A refusal or an inability is recorded with its reason.", nameof(reasonItemId));

        // A patient who refused counselling did not take a leaflet either. Recording one would make
        // the refusal read as a partial success.
        if (status is not CounselingStatus.Done && patientLeafletVersionId is not null)
        {
            throw new ArgumentException(
                "A counselling that did not happen cannot have handed over a leaflet.",
                nameof(patientLeafletVersionId));
        }

        return new CounselingRecord
        {
            DispenseId = dispenseId,
            PatientId = patientId,
            PharmacistUserId = pharmacistUserId,
            Status = status,
            Language = language,
            ReasonItemId = status is CounselingStatus.Done ? null : reasonItemId,
            PatientLeafletVersionId = patientLeafletVersionId,
            CounseledAt = counseledAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>Records a topic as covered. Only a counselling that happened can have covered anything.</summary>
    public CounselingTopicCovered Cover(Guid topicItemId)
    {
        if (Status is not CounselingStatus.Done)
            throw new InvalidOperationException("A refused or impossible counselling covered no topics.");

        if (topicItemId == Guid.Empty)
            throw new ArgumentException("A topic is required.", nameof(topicItemId));

        var existing = _topics.FirstOrDefault(t => t.TopicItemId == topicItemId);

        if (existing is not null)
            return existing;

        var topic = CounselingTopicCovered.Create(Id, topicItemId);
        _topics.Add(topic);

        return topic;
    }
}

/// <summary>One coded topic covered in a counselling episode (spec §31).</summary>
public sealed class CounselingTopicCovered : AuditableEntity
{
    public Guid CounselingRecordId { get; private set; }

    public Guid TopicItemId { get; private set; }

    private CounselingTopicCovered()
    {
    }

    internal static CounselingTopicCovered Create(Guid counselingRecordId, Guid topicItemId) =>
        new() { CounselingRecordId = counselingRecordId, TopicItemId = topicItemId };
}

/// <summary>
/// When counselling is required before medicine may leave the counter (spec §31). One row per
/// facility or one enterprise default; the resolver takes the facility's row, then the enterprise
/// one, then <see cref="BuiltIn"/>.
///
/// <see cref="BlocksHandover"/> is the sharp end. Off, the policy is a prompt; on, the hand-over is
/// refused until a counselling record exists -- including a refusal, which is why refusals are
/// modelled. Without that escape a policy with teeth would strand a patient who simply said no.
/// </summary>
public sealed class CounselingPolicy : AuditableEntity
{
    /// <summary>Required for controlled and high-alert medicines and for a first fill, and it blocks -- but a refusal satisfies it.</summary>
    public static (bool Controlled, bool HighAlert, bool Hazardous, bool FirstFill, bool Blocks) BuiltIn =>
        (true, true, true, true, false);

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public bool RequireForControlled { get; private set; }

    public bool RequireForHighAlert { get; private set; }

    public bool RequireForHazardous { get; private set; }

    /// <summary>The first time this patient receives this medicine anywhere in the hospital.</summary>
    public bool RequireForFirstFill { get; private set; }

    /// <summary>Whether a missing record refuses the hand-over, or only prompts for one.</summary>
    public bool BlocksHandover { get; private set; }

    public bool IsActive { get; private set; }

    private CounselingPolicy()
    {
    }

    public static CounselingPolicy Create(
        Guid? facilityId,
        bool requireForControlled,
        bool requireForHighAlert,
        bool requireForHazardous,
        bool requireForFirstFill,
        bool blocksHandover)
    {
        var policy = new CounselingPolicy { FacilityId = facilityId, IsActive = true };

        policy.Update(requireForControlled, requireForHighAlert, requireForHazardous, requireForFirstFill, blocksHandover);

        return policy;
    }

    public void Update(
        bool requireForControlled,
        bool requireForHighAlert,
        bool requireForHazardous,
        bool requireForFirstFill,
        bool blocksHandover)
    {
        RequireForControlled = requireForControlled;
        RequireForHighAlert = requireForHighAlert;
        RequireForHazardous = requireForHazardous;
        RequireForFirstFill = requireForFirstFill;
        BlocksHandover = blocksHandover;
    }

    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Whether this dispense needs counselling, given what is in it. Static so the page and the
    /// server reach the same answer from the same four facts.
    /// </summary>
    public static bool IsRequired(
        bool requireForControlled,
        bool requireForHighAlert,
        bool requireForHazardous,
        bool requireForFirstFill,
        bool hasControlled,
        bool hasHighAlert,
        bool hasHazardous,
        bool isFirstFill) =>
        (requireForControlled && hasControlled)
        || (requireForHighAlert && hasHighAlert)
        || (requireForHazardous && hasHazardous)
        || (requireForFirstFill && isFirstFill);
}
