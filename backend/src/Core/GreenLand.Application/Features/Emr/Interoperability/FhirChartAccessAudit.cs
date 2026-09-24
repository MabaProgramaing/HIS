using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients;
using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability;

/// <summary>
/// The audit call every FHIR read makes, written once (HIS-152).
///
/// <para>
/// <b>What was wrong.</b> Opening a patient's chart through the internal API wrote
/// <c>emr.patient.chart_viewed</c> — or <c>emr.patient.sensitive_chart_accessed</c> for a patient
/// classified <c>Sensitive</c> or <c>Restricted</c>. Reading <b>the same chart</b> through the FHIR door
/// wrote <b>nothing</b>, across all five resource handlers. An integration engine could pull a
/// consultant's medication history and the trail would not show that anyone had looked.
/// </para>
///
/// <para>
/// <b>Why it is one method and not five copies.</b> HIS-151 was a rule stated in two places that drifted
/// apart; five places would drift faster. The branch on
/// <see cref="PatientConfidentialityLevel"/> in particular is the part a later handler would forget,
/// and forgetting it is not a missing row — it is a <b>sensitive</b> access recorded as an ordinary one,
/// which is worse, because the trail then looks complete.
/// </para>
///
/// <para>
/// <b>Origin and session are not passed here.</b> <see cref="IAuditService"/> fills them from the request
/// in flight (HIS-153), which is exactly why that task was sequenced ahead of this one: these five call
/// sites would otherwise have been five more that could not say where the export went.
/// </para>
/// </summary>
internal static class FhirChartAccessAudit
{
    /// <summary>
    /// The patient's confidentiality level, for the branch above (HIS-178).
    ///
    /// <para>
    /// The five original handlers each inline this lookup inside their own projection, which saves a round
    /// trip. The nine added by HIS-178 call this instead: eight hand-written copies of the same subquery
    /// would be eight chances to get it wrong, and <b>a wrong level is not a missing row — it is a
    /// sensitive access recorded as an ordinary one</b>, which is worse because the trail then looks
    /// complete.
    /// </para>
    /// </summary>
    internal static async Task<PatientConfidentialityLevel> ConfidentialityOfAsync(
        IApplicationDbContext dbContext, Guid patientId, CancellationToken cancellationToken) =>
        await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == patientId)
            .Select(p => p.ConfidentialityLevel)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Decides whether this caller may have the resource, and records what happened either way (HIS-187).
    ///
    /// <para>
    /// <b>Why gating and auditing are one call rather than two.</b> HIS-177 gated the <c>Patient</c> route
    /// and its own escalation recorded the asymmetry it left: a confidential patient's demographics were
    /// refused at the FHIR door while their allergies, diagnoses, encounters and medication requests were
    /// not. Twelve handlers needed the same check, and twelve explicit calls would be <b>twelve places a
    /// thirteenth route can forget</b> — the shape HIS-177's own meta-finding warns about.
    /// </para>
    ///
    /// <para>
    /// HIS-178 had already made every one of these handlers call <b>this method</b> to record the export.
    /// Fusing the gate into it means <b>a handler cannot audit an export without also gating it</b>: there
    /// is no door that writes the access row and skips the check, because there is only one door. The
    /// reflection guard that asserts every handler takes <see cref="IAuditService"/> therefore now asserts
    /// the gate as well, by construction rather than by inspection.
    /// </para>
    ///
    /// <para>
    /// <b>Returns the error to fail with, or null to proceed</b> — an <see cref="Error"/> rather than a
    /// <c>Result</c> because each caller returns a different FHIR payload type, the same reason
    /// <see cref="PatientConfidentialityGate.CheckAsync(IAuditService, ICurrentUserService, Guid, string, CancellationToken, string?, string?)"/>
    /// does. The refusal is audited by the gate before it comes back, so a refused attempt on a
    /// colleague's chart is in the trail whichever resource was asked for.
    /// </para>
    /// </summary>
    /// <param name="entityType">The internal entity read, e.g. <c>nameof(Encounter)</c> — kept consistent
    /// with the rest of the audit trail rather than switched to the FHIR name.</param>
    /// <param name="fhirResourceType">The FHIR resource it was served as. Recorded in metadata alongside
    /// the door, so "the same chart, read twice, through two doors" is answerable from the trail — which
    /// is the question HIS-152 existed to make askable.</param>
    internal static async Task<Error?> GateAndRecordAsync(
        IAuditService auditService,
        ICurrentUserService currentUser,
        Guid patientId,
        PatientConfidentialityLevel confidentialityLevel,
        string entityType,
        Guid entityId,
        string fhirResourceType,
        CancellationToken cancellationToken)
    {
        var denial = await PatientConfidentialityGate.CheckAsync(
            auditService, currentUser, patientId, confidentialityLevel, cancellationToken,
            door: "fhir", fhirResourceType: fhirResourceType);

        if (denial is { } forbidden)
            return forbidden;

        await auditService.RecordAsync(
            confidentialityLevel == PatientConfidentialityLevel.Normal
                ? ClinicalAuditEventTypes.PatientChartViewed
                : ClinicalAuditEventTypes.SensitivePatientChartAccessed,
            AuditResults.Success,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            patientId: patientId,
            entityType: entityType,
            entityId: entityId,
            metadata: $"{{\"door\":\"fhir\",\"resourceType\":\"{fhirResourceType}\"}}",
            cancellationToken: cancellationToken);

        return null;
    }
}
