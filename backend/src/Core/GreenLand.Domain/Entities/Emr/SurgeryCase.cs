using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One operative episode from booking to operative report (Master EMR Spec §29). Modelled as three
/// stages rather than one large form, because a surgical case is documented by different people at
/// different times: pre-op before the patient goes down, intra-op in theatre, post-op in recovery.
///
/// Each stage can only be written while the case is in it or has passed it, and the case moves
/// forward one stage at a time -- there is no jumping from booked to completed.
/// </summary>
public sealed class SurgeryCase : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? AdmissionId { get; private set; }

    /// <summary>Planned procedure (ProcedureDefinition, policy §12); <see cref="PlannedProcedureName"/> keeps the text snapshot.</summary>
    public Guid? PlannedProcedureDefinitionId { get; private set; }

    public string PlannedProcedureName { get; private set; } = null!;

    public Guid? PreOperativeDiagnosisId { get; private set; }

    public string? PreOperativeDiagnosisText { get; private set; }

    public Guid PrimarySurgeonId { get; private set; }

    public string? Assistants { get; private set; }

    public Laterality Laterality { get; private set; }

    public Guid? AnatomicalSiteItemId { get; private set; }

    public string? AnatomicalSite { get; private set; }

    public DateTimeOffset ScheduledFor { get; private set; }

    public string? TheatreLocation { get; private set; }

    public SurgeryCaseStatus Status { get; private set; }

    // --- Pre-op -------------------------------------------------------------

    public Guid? ConsentId { get; private set; }

    public bool SafetyChecklistCompleted { get; private set; }

    public string? PreOperativeAssessment { get; private set; }

    public Guid? AsaClassificationItemId { get; private set; }

    public string? AsaClassification { get; private set; }

    public string? PreOperativeRisks { get; private set; }

    // --- Intra-op -----------------------------------------------------------

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Guid? PerformedProcedureDefinitionId { get; private set; }

    public string? PerformedProcedureName { get; private set; }

    public string? OperativeFindings { get; private set; }

    public string? ImplantsUsed { get; private set; }

    public string? MaterialsUsed { get; private set; }

    /// <summary>Estimated blood loss in millilitres (structured-data policy: a number, not text).
    /// <see cref="EstimatedBloodLoss"/> keeps the readable snapshot, and the text of records made before it.</summary>
    public int? EstimatedBloodLossMl { get; private set; }

    public string? EstimatedBloodLoss { get; private set; }

    public string? IntraOperativeComplications { get; private set; }

    // --- Post-op ------------------------------------------------------------

    public Guid? PostOperativeDiagnosisId { get; private set; }

    public string? PostOperativeDiagnosisText { get; private set; }

    public string? RecoveryNotes { get; private set; }

    public string? PostOperativeInstructions { get; private set; }

    public ProcedureOutcome? Outcome { get; private set; }

    public string? OperativeReport { get; private set; }

    public Guid? ReportSignedBy { get; private set; }

    public DateTimeOffset? ReportSignedAt { get; private set; }

    public string? CancellationReason { get; private set; }

    private SurgeryCase()
    {
    }

    public static SurgeryCase Book(
        Guid patientId,
        string plannedProcedureName,
        Guid primarySurgeonId,
        DateTimeOffset scheduledFor,
        Laterality laterality = Laterality.NotApplicable,
        Guid? encounterId = null,
        Guid? admissionId = null,
        Guid? plannedProcedureDefinitionId = null,
        Guid? preOperativeDiagnosisId = null,
        string? preOperativeDiagnosisText = null,
        Guid? anatomicalSiteItemId = null,
        string? anatomicalSite = null,
        string? assistants = null,
        string? theatreLocation = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(plannedProcedureName))
            throw new ArgumentException("Planned procedure is required.", nameof(plannedProcedureName));

        if (primarySurgeonId == Guid.Empty)
            throw new ArgumentException("Primary surgeon is required.", nameof(primarySurgeonId));

        var surgeryCase = new SurgeryCase
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AdmissionId = admissionId,
            PlannedProcedureDefinitionId = plannedProcedureDefinitionId,
            PlannedProcedureName = plannedProcedureName.Trim(),
            PreOperativeDiagnosisId = preOperativeDiagnosisId,
            PreOperativeDiagnosisText = Clean(preOperativeDiagnosisText),
            PrimarySurgeonId = primarySurgeonId,
            Assistants = Clean(assistants),
            Laterality = laterality,
            AnatomicalSiteItemId = anatomicalSiteItemId,
            AnatomicalSite = Clean(anatomicalSite),
            ScheduledFor = scheduledFor,
            TheatreLocation = Clean(theatreLocation),
            Status = SurgeryCaseStatus.Booked,
        };

        surgeryCase.AddDomainEvent(new SurgeryCaseBookedDomainEvent(
            surgeryCase.Id, surgeryCase.PatientId, surgeryCase.PlannedProcedureName, surgeryCase.ScheduledFor));

        return surgeryCase;
    }

    public void RecordPreOperative(
        Guid? consentId,
        bool safetyChecklistCompleted,
        string? preOperativeAssessment,
        Guid? asaClassificationItemId,
        string? asaClassification,
        string? preOperativeRisks)
    {
        EnsureNotClosed();

        ConsentId = consentId;
        SafetyChecklistCompleted = safetyChecklistCompleted;
        PreOperativeAssessment = Clean(preOperativeAssessment);
        AsaClassificationItemId = asaClassificationItemId;
        AsaClassification = Clean(asaClassification);
        PreOperativeRisks = Clean(preOperativeRisks);
    }

    /// <summary>
    /// Moves the case into theatre. Consent and the safety checklist are enforced here rather than
    /// in the UI, because "start the operation" is the last point at which they can still be caught.
    /// </summary>
    public void Start(DateTimeOffset startedAt)
    {
        if (Status != SurgeryCaseStatus.Booked)
            throw new InvalidOperationException("Only a booked case can be started.");

        if (ConsentId is null)
            throw new InvalidOperationException("A recorded consent is required before the case can start.");

        if (!SafetyChecklistCompleted)
            throw new InvalidOperationException("The surgical safety checklist must be completed before the case can start.");

        Status = SurgeryCaseStatus.InTheatre;
        StartedAt = startedAt;
    }

    public void RecordIntraOperative(
        Guid? performedProcedureDefinitionId,
        string? performedProcedureName,
        string? operativeFindings,
        string? implantsUsed,
        string? materialsUsed,
        string? estimatedBloodLoss,
        string? intraOperativeComplications,
        int? estimatedBloodLossMl = null)
    {
        if (Status != SurgeryCaseStatus.InTheatre)
            throw new InvalidOperationException("Intra-operative detail can only be recorded while the case is in theatre.");

        if (estimatedBloodLossMl is < 0)
            throw new ArgumentException("Estimated blood loss cannot be negative.", nameof(estimatedBloodLossMl));

        PerformedProcedureDefinitionId = performedProcedureDefinitionId;
        PerformedProcedureName = Clean(performedProcedureName);
        OperativeFindings = Clean(operativeFindings);
        ImplantsUsed = Clean(implantsUsed);
        MaterialsUsed = Clean(materialsUsed);
        EstimatedBloodLossMl = estimatedBloodLossMl;
        EstimatedBloodLoss = estimatedBloodLossMl is { } ml ? $"{ml} mL" : Clean(estimatedBloodLoss);
        IntraOperativeComplications = Clean(intraOperativeComplications);
    }

    public void MoveToRecovery(DateTimeOffset endedAt)
    {
        if (Status != SurgeryCaseStatus.InTheatre)
            throw new InvalidOperationException("Only a case in theatre can move to recovery.");

        if (StartedAt is { } startedAt && endedAt < startedAt)
            throw new ArgumentException("The case cannot end before it started.", nameof(endedAt));

        Status = SurgeryCaseStatus.InRecovery;
        EndedAt = endedAt;
    }

    public void RecordPostOperative(
        Guid? postOperativeDiagnosisId,
        string? postOperativeDiagnosisText,
        string? recoveryNotes,
        string? postOperativeInstructions,
        ProcedureOutcome? outcome,
        string? operativeReport)
    {
        if (Status is not (SurgeryCaseStatus.InRecovery or SurgeryCaseStatus.Completed))
            throw new InvalidOperationException("Post-operative detail can only be recorded once the case has left theatre.");

        if (Status == SurgeryCaseStatus.Completed)
            throw new InvalidOperationException("The operative report is signed; record an addendum on the clinical note instead.");

        PostOperativeDiagnosisId = postOperativeDiagnosisId;
        PostOperativeDiagnosisText = Clean(postOperativeDiagnosisText);
        RecoveryNotes = Clean(recoveryNotes);
        PostOperativeInstructions = Clean(postOperativeInstructions);
        Outcome = outcome;
        OperativeReport = Clean(operativeReport);
    }

    /// <summary>Signing the operative report closes the case; from then on it is read-only.</summary>
    public void SignOperativeReport(Guid signedBy, DateTimeOffset signedAt)
    {
        if (Status != SurgeryCaseStatus.InRecovery)
            throw new InvalidOperationException("Only a case in recovery can have its operative report signed.");

        if (string.IsNullOrWhiteSpace(OperativeReport))
            throw new InvalidOperationException("The operative report must be written before it can be signed.");

        Status = SurgeryCaseStatus.Completed;
        ReportSignedBy = signedBy;
        ReportSignedAt = signedAt;

        AddDomainEvent(new SurgeryCaseCompletedDomainEvent(Id, PatientId, PerformedProcedureName ?? PlannedProcedureName));
    }

    public void Cancel(string reason)
    {
        if (Status is SurgeryCaseStatus.Completed or SurgeryCaseStatus.Cancelled)
            throw new InvalidOperationException("This case can no longer be cancelled.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = SurgeryCaseStatus.Cancelled;
        CancellationReason = reason.Trim();
    }

    private void EnsureNotClosed()
    {
        if (Status is SurgeryCaseStatus.Completed or SurgeryCaseStatus.Cancelled)
            throw new InvalidOperationException("This case is closed and can no longer be edited.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
