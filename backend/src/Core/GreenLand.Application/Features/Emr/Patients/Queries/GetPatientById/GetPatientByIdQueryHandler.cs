using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;

/// <summary>
/// The one place a patient's chart is "opened" (the frontend's patient-chart page fetches this
/// once on load) -- writes the spec §86 "Patient chart viewed"/"Sensitive chart accessed" audit
/// event here, the first query handler in this codebase to call IAuditService (every prior caller
/// was a command handler). See PHASE_19_SECURITY_HARDENING_BLUEPRINT.md.
///
/// <para>
/// <b>And, since HIS-149, enforces the classification rather than just naming it.</b> Before that
/// this handler projected the whole chart -- MRN, national ID, passport, phone, address, guardian --
/// and only then computed <c>isSensitive</c> to pick between two audit event names. The full DTO
/// went back either way, so <c>Sensitive</c> and <c>Restricted</c> changed an audit row and nothing
/// a caller could see.
/// </para>
///
/// <para>
/// A chart read is <b>refused</b>, not redacted: the two search paths redact because a patient who
/// cannot be found is looked up another way, but a chart that opens half-empty invites exactly the
/// workaround the classification exists to prevent. The port is
/// <c>DownloadEmployeeDocumentQueryHandler</c>, the one of this codebase's four confidentiality
/// precedents that enforces <c>Restricted</c> as "a real access gate" -- including its rule that the
/// <b>denial is audited too</b>, so a refused attempt on a sensitive chart leaves a trail.
/// </para></summary>
public sealed class GetPatientByIdQueryHandler(IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetPatientByIdQuery, Result<PatientDto>>
{
    public async Task<Result<PatientDto>> Handle(GetPatientByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Patients
            .AsNoTracking()
            .Where(p => p.Id == request.Id)
            .Select(p => new PatientDto(
                p.Id,
                p.Mrn,
                p.Name.FirstName,
                p.Name.LastName,
                p.Name.MiddleName,
                p.DateOfBirth,
                p.BiologicalSex.ToString(),
                p.Gender,
                p.BloodType.ToString(),
                p.PhoneNumber,
                p.Email,
                p.AddressLine,
                p.City,
                p.NationalId,
                p.IsActive,
                p.ConfidentialityLevel.ToString(),
                p.CreatedAt,
                p.PassportNumber,
                p.ExternalIdentifiers,
                p.ArabicName,
                p.MaritalStatusItemId,
                p.MaritalStatus,
                p.NationalityItemId,
                p.Nationality,
                p.PreferredLanguageItemId,
                p.PreferredLanguage,
                p.OccupationItemId,
                p.Occupation,
                p.CityItemId,
                p.SecondaryPhoneNumber,
                p.Country,
                p.EmergencyContactName,
                p.EmergencyContactRelationItemId,
                p.EmergencyContactRelation,
                p.EmergencyContactPhone,
                p.GuardianName,
                p.GuardianRelationItemId,
                p.GuardianRelation,
                p.GuardianPhone,
                p.GuardianAuthorizationInfo,
                p.IsDeceased,
                p.DeceasedAt,
                p.IsVip))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<PatientDto>(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."));

        var isSensitive = dto.ConfidentialityLevel != nameof(PatientConfidentialityLevel.Normal);

        if (isSensitive && !currentUser.HasPermission(PatientDto.RestrictedPermissionCode))
        {
            // The denial is audited, not just the success -- DownloadEmployeeDocumentQueryHandler's rule,
            // and the one that matters most here: a refused attempt on a colleague's chart is precisely
            // the event an information-governance team goes looking for.
            await auditService.RecordAsync(
                ClinicalAuditEventTypes.SensitivePatientChartAccessed,
                AuditResults.Failure,
                actorUserId: currentUser.UserId,
                actorUsername: currentUser.Username,
                patientId: dto.Id,
                entityType: nameof(Patient),
                entityId: dto.Id,
                metadata: $"{{\"confidentialityLevel\":\"{dto.ConfidentialityLevel}\",\"reason\":\"RestrictedAccessDenied\"}}",
                cancellationToken: cancellationToken);

            // The DTO was materialised before this check and is discarded here rather than returned. It
            // never left the handler, so nothing leaked; doing it this way keeps the read at ONE database
            // round trip instead of adding a classification probe to every chart open, which HIS-129's
            // query-count discipline would have counted.
            return Result.Failure<PatientDto>(Error.Forbidden(
                "Patient.RestrictedAccessDenied",
                "This patient is classified as confidential and requires additional permission to view."));
        }

        await auditService.RecordAsync(
            isSensitive ? ClinicalAuditEventTypes.SensitivePatientChartAccessed : ClinicalAuditEventTypes.PatientChartViewed,
            AuditResults.Success,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            patientId: dto.Id,
            entityType: nameof(Patient),
            entityId: dto.Id,
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }
}
