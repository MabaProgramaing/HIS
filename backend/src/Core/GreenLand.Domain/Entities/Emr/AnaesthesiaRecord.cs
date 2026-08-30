using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The anaesthetic record for a surgical case (Master EMR Spec §30): the pre-anaesthesia
/// assessment and plan, then a time-ordered log of what happened during the case, then recovery.
///
/// The intra-operative part is a timeline of <see cref="AnaesthesiaEvent"/> rows rather than a set
/// of fields, because "what was given and when" is the question an anaesthetic chart exists to
/// answer, and it cannot be captured as a single snapshot.
/// </summary>
public sealed class AnaesthesiaRecord : AuditableEntity
{
    public Guid SurgeryCaseId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid AnaesthetistId { get; private set; }

    public AnaesthesiaType AnaesthesiaType { get; private set; }

    public AnaesthesiaRecordStatus Status { get; private set; }

    // --- Pre-anaesthesia assessment ----------------------------------------

    public Guid? AsaClassificationItemId { get; private set; }

    public string? AsaClassification { get; private set; }

    public Guid? AirwayAssessmentItemId { get; private set; }

    public string? AirwayAssessment { get; private set; }

    public string? RelevantHistory { get; private set; }

    public string? FastingStatus { get; private set; }

    public string? AnaesthesiaPlan { get; private set; }

    public string? IdentifiedRisks { get; private set; }

    // --- Intra-operative ----------------------------------------------------

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string? MonitoringUsed { get; private set; }

    // --- Recovery -----------------------------------------------------------

    public string? RecoveryNotes { get; private set; }

    public int? AldreteScore { get; private set; }

    public string? PostAnaestheticInstructions { get; private set; }

    private AnaesthesiaRecord()
    {
    }

    public static AnaesthesiaRecord StartAssessment(
        Guid surgeryCaseId,
        Guid patientId,
        Guid anaesthetistId,
        AnaesthesiaType anaesthesiaType,
        Guid? asaClassificationItemId = null,
        string? asaClassification = null,
        Guid? airwayAssessmentItemId = null,
        string? airwayAssessment = null,
        string? relevantHistory = null,
        string? fastingStatus = null,
        string? anaesthesiaPlan = null,
        string? identifiedRisks = null)
    {
        if (surgeryCaseId == Guid.Empty)
            throw new ArgumentException("Surgery case is required.", nameof(surgeryCaseId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (anaesthetistId == Guid.Empty)
            throw new ArgumentException("Anaesthetist is required.", nameof(anaesthetistId));

        return new AnaesthesiaRecord
        {
            SurgeryCaseId = surgeryCaseId,
            PatientId = patientId,
            AnaesthetistId = anaesthetistId,
            AnaesthesiaType = anaesthesiaType,
            Status = AnaesthesiaRecordStatus.Assessment,
            AsaClassificationItemId = asaClassificationItemId,
            AsaClassification = Clean(asaClassification),
            AirwayAssessmentItemId = airwayAssessmentItemId,
            AirwayAssessment = Clean(airwayAssessment),
            RelevantHistory = Clean(relevantHistory),
            FastingStatus = Clean(fastingStatus),
            AnaesthesiaPlan = Clean(anaesthesiaPlan),
            IdentifiedRisks = Clean(identifiedRisks),
        };
    }

    public void UpdateAssessment(
        AnaesthesiaType anaesthesiaType,
        Guid? asaClassificationItemId,
        string? asaClassification,
        Guid? airwayAssessmentItemId,
        string? airwayAssessment,
        string? relevantHistory,
        string? fastingStatus,
        string? anaesthesiaPlan,
        string? identifiedRisks)
    {
        if (Status == AnaesthesiaRecordStatus.Completed)
            throw new InvalidOperationException("A completed anaesthesia record can no longer be edited.");

        AnaesthesiaType = anaesthesiaType;
        AsaClassificationItemId = asaClassificationItemId;
        AsaClassification = Clean(asaClassification);
        AirwayAssessmentItemId = airwayAssessmentItemId;
        AirwayAssessment = Clean(airwayAssessment);
        RelevantHistory = Clean(relevantHistory);
        FastingStatus = Clean(fastingStatus);
        AnaesthesiaPlan = Clean(anaesthesiaPlan);
        IdentifiedRisks = Clean(identifiedRisks);
    }

    public void Begin(DateTimeOffset startedAt, string? monitoringUsed)
    {
        if (Status != AnaesthesiaRecordStatus.Assessment)
            throw new InvalidOperationException("Anaesthesia has already begun.");

        Status = AnaesthesiaRecordStatus.InProgress;
        StartedAt = startedAt;
        MonitoringUsed = Clean(monitoringUsed);
    }

    /// <summary>Guards timeline logging, which happens through the event's own repository.</summary>
    public void EnsureEventsCanBeLogged()
    {
        if (Status != AnaesthesiaRecordStatus.InProgress)
            throw new InvalidOperationException("Events can only be logged while anaesthesia is in progress.");
    }

    public void Complete(
        DateTimeOffset endedAt,
        string? recoveryNotes,
        int? aldreteScore,
        string? postAnaestheticInstructions)
    {
        if (Status != AnaesthesiaRecordStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress anaesthesia record can be completed.");

        if (StartedAt is { } startedAt && endedAt < startedAt)
            throw new ArgumentException("Anaesthesia cannot end before it started.", nameof(endedAt));

        if (aldreteScore is { } score && (score < 0 || score > 10))
            throw new ArgumentException("The Aldrete score is scored out of 10.", nameof(aldreteScore));

        Status = AnaesthesiaRecordStatus.Completed;
        EndedAt = endedAt;
        RecoveryNotes = Clean(recoveryNotes);
        AldreteScore = aldreteScore;
        PostAnaestheticInstructions = Clean(postAnaestheticInstructions);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
