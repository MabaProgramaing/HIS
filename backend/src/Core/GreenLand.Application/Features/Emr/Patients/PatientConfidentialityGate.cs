using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients;

/// <summary>
/// The one place that decides whether a caller may read a confidential patient, and audits the refusal
/// (HIS-149 established the rule; HIS-177 extracted it so a second door could obey it).
///
/// <para>
/// <b>Why this is a shared type rather than a rule written twice.</b> HIS-149 put the check inline in
/// <c>GetPatientByIdQueryHandler</c>, and within the same session the FHIR door was found returning the
/// same patient to the same caller — <b>a caller refused at <c>/api/v1/emr/patients/{id}</c> could still
/// export them at <c>/api/v1/emr/fhir/r4/Patient/{id}</c></b>. That is not a missed copy; it is what a
/// rule with no single home does. HIS-176 had just fixed the same shape one surface over, where a palette
/// redacted a patient by name and disclosed them by medication.
/// </para>
///
/// <para>
/// <b>The refusal is audited, not only the success.</b> A refused attempt on a colleague's chart is
/// precisely the event an information-governance team goes looking for, so it is recorded as a failure
/// against the same event type a successful sensitive read writes.
/// </para>
/// </summary>
internal static class PatientConfidentialityGate
{
    /// <summary>Anything but <c>Normal</c> needs the extra tier. Compared by name, because one caller
    /// holds the level as a string in its DTO and the other as the enum.</summary>
    internal static bool IsConfidential(string confidentialityLevel) =>
        confidentialityLevel != nameof(PatientConfidentialityLevel.Normal);

    internal static bool IsConfidential(PatientConfidentialityLevel level) =>
        level != PatientConfidentialityLevel.Normal;

    /// <summary>
    /// The error to fail with, or <c>null</c> when the caller may proceed. Audits the denial before
    /// returning it.
    ///
    /// <para>
    /// Returns an <see cref="Error"/> rather than a <c>Result</c> because the two callers return different
    /// payload types; each wraps it in its own <c>Result.Failure&lt;T&gt;</c>.
    /// </para>
    /// </summary>
    /// <param name="door">Which surface asked — omitted for the internal API, <c>"fhir"</c> for the
    /// interoperability door. Recorded in the metadata so "refused at one door, tried at another" is
    /// answerable from the trail, which is the question that made this gate necessary.</param>
    /// <summary>
    /// The enum overload, added when the population went from two callers to thirteen (HIS-187). Every FHIR
    /// handler holds the level as the enum; only the internal DTO holds it as a string, so converting at
    /// each call site would have put <c>.ToString()</c> in twelve places to suit the one caller that needs
    /// it.
    /// </summary>
    internal static Task<Error?> CheckAsync(
        IAuditService auditService,
        ICurrentUserService currentUser,
        Guid patientId,
        PatientConfidentialityLevel confidentialityLevel,
        CancellationToken cancellationToken,
        string? door = null,
        string? fhirResourceType = null) =>
        CheckAsync(
            auditService, currentUser, patientId, confidentialityLevel.ToString(), cancellationToken,
            door, fhirResourceType);

    internal static async Task<Error?> CheckAsync(
        IAuditService auditService,
        ICurrentUserService currentUser,
        Guid patientId,
        string confidentialityLevel,
        CancellationToken cancellationToken,
        string? door = null,
        string? fhirResourceType = null)
    {
        if (!IsConfidential(confidentialityLevel) || currentUser.HasPermission(PatientDto.RestrictedPermissionCode))
            return null;

        var metadata = door is null
            ? $"{{\"confidentialityLevel\":\"{confidentialityLevel}\",\"reason\":\"RestrictedAccessDenied\"}}"
            : $"{{\"confidentialityLevel\":\"{confidentialityLevel}\",\"reason\":\"RestrictedAccessDenied\","
              + $"\"door\":\"{door}\",\"resourceType\":\"{fhirResourceType}\"}}";

        await auditService.RecordAsync(
            ClinicalAuditEventTypes.SensitivePatientChartAccessed,
            AuditResults.Failure,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            patientId: patientId,
            entityType: nameof(Patient),
            entityId: patientId,
            metadata: metadata,
            cancellationToken: cancellationToken);

        return Error.Forbidden(
            "Patient.RestrictedAccessDenied",
            "This patient is classified as confidential and requires additional permission to view.");
    }
}
