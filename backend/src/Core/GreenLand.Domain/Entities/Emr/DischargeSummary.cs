using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Structured discharge summary (spec §57/§58). Narrative sections are legitimately narrative
/// (hospital course, findings); diagnoses stay coded. Editable while Draft, frozen at Final.
/// </summary>
public sealed class DischargeSummary : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid? AdmissionId { get; private set; }

    public string? AdmissionReason { get; private set; }

    public string? AdmissionDiagnosisText { get; private set; }

    /// <summary>Coded final diagnosis (DiagnosisDefinition, policy §12); <see cref="FinalDiagnosisText"/> keeps the text snapshot.</summary>
    public Guid? FinalDiagnosisId { get; private set; }

    public string? FinalDiagnosisText { get; private set; }

    public string? RelevantHistory { get; private set; }

    public string? KeyFindings { get; private set; }

    public string? ProceduresSummary { get; private set; }

    public string? SurgerySummary { get; private set; }

    public string? LaboratorySummary { get; private set; }

    public string? RadiologySummary { get; private set; }

    public string? HospitalCourse { get; private set; }

    public string? ConditionAtDischarge { get; private set; }

    public string? DischargeMedications { get; private set; }

    public string? FollowUpInstructions { get; private set; }

    public string? Diet { get; private set; }

    public string? Activity { get; private set; }

    public string? WarningSigns { get; private set; }

    public DischargeSummaryStatus Status { get; private set; }

    public Guid PreparedBy { get; private set; }

    public DateTimeOffset PreparedAt { get; private set; }

    public Guid? FinalizedBy { get; private set; }

    public DateTimeOffset? FinalizedAt { get; private set; }

    private DischargeSummary()
    {
    }

    public static DischargeSummary Create(
        Guid patientId,
        Guid encounterId,
        Guid preparedBy,
        DateTimeOffset preparedAt,
        Guid? admissionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (preparedBy == Guid.Empty)
            throw new ArgumentException("The preparing provider is required.", nameof(preparedBy));

        return new DischargeSummary
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AdmissionId = admissionId,
            Status = DischargeSummaryStatus.Draft,
            PreparedBy = preparedBy,
            PreparedAt = preparedAt,
        };
    }

    public void UpdateContent(
        string? admissionReason,
        string? admissionDiagnosisText,
        Guid? finalDiagnosisId,
        string? finalDiagnosisText,
        string? relevantHistory,
        string? keyFindings,
        string? proceduresSummary,
        string? surgerySummary,
        string? laboratorySummary,
        string? radiologySummary,
        string? hospitalCourse,
        string? conditionAtDischarge,
        string? dischargeMedications,
        string? followUpInstructions,
        string? diet,
        string? activity,
        string? warningSigns)
    {
        if (Status != DischargeSummaryStatus.Draft)
            throw new InvalidOperationException("A finalized discharge summary cannot be edited.");

        AdmissionReason = Clean(admissionReason);
        AdmissionDiagnosisText = Clean(admissionDiagnosisText);
        FinalDiagnosisId = finalDiagnosisId;
        FinalDiagnosisText = Clean(finalDiagnosisText);
        RelevantHistory = Clean(relevantHistory);
        KeyFindings = Clean(keyFindings);
        ProceduresSummary = Clean(proceduresSummary);
        SurgerySummary = Clean(surgerySummary);
        LaboratorySummary = Clean(laboratorySummary);
        RadiologySummary = Clean(radiologySummary);
        HospitalCourse = Clean(hospitalCourse);
        ConditionAtDischarge = Clean(conditionAtDischarge);
        DischargeMedications = Clean(dischargeMedications);
        FollowUpInstructions = Clean(followUpInstructions);
        Diet = Clean(diet);
        Activity = Clean(activity);
        WarningSigns = Clean(warningSigns);
    }

    public void Finalize(Guid finalizedBy, DateTimeOffset finalizedAt)
    {
        if (Status != DischargeSummaryStatus.Draft)
            throw new InvalidOperationException("This discharge summary is already finalized.");

        if (finalizedBy == Guid.Empty)
            throw new ArgumentException("The finalizing provider is required.", nameof(finalizedBy));

        Status = DischargeSummaryStatus.Final;
        FinalizedBy = finalizedBy;
        FinalizedAt = finalizedAt;

        AddDomainEvent(new DischargeSummaryFinalizedDomainEvent(Id, PatientId));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
