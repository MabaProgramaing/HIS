using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;

/// <summary>
/// Patient lookup for the search screen. Matches every identifier a front desk or clinician has to
/// hand -- MRN, national ID, passport, phone, either name spelling, or a date of birth -- and
/// returns each hit with its current inpatient location and last encounter so the searcher can
/// route the patient without opening the chart (Master EMR Spec §13).
///
/// <para>
/// <b>That last sentence is why this handler needed HIS-149 most.</b> It had eight <c>.Where</c>
/// clauses and <b>none on <c>ConfidentialityLevel</c></b>, and it wrote <b>no audit event at all</b>
/// -- so a patient classified <c>Sensitive</c> or <c>Restricted</c> came back here with their MRN,
/// national ID, phone, date of birth <b>and their current ward and bed</b>, leaving no trace. For the
/// case the classification exists for -- a staff member registered as a patient -- that is the whole
/// leak, reachable by typing a surname.
/// </para>
///
/// <para>
/// Sensitive rows are now <b>redacted, not removed</b>: a patient who cannot be found is looked up
/// another way, which is worse than a row that says "you may not see this". The port is
/// <c>ListGrievancesQueryHandler</c> -- collect the restricted rows after the page materialises,
/// redact them all when the caller lacks the tier, and write <b>one</b> audit event naming the ids
/// when the caller holds it and therefore actually saw them.
/// </para></summary>
public sealed class SearchPatientsQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<SearchPatientsQuery, Result<CursorPagedResult<PatientSearchResultDto>>>
{
    /// <summary>
    /// Narrows the search to patients who *have* something, rather than who are called something
    /// (spec §13, §97). Each filter is a separate EXISTS against the clinical record so they
    /// compose: an orthopaedics visit this month AND a coded leg fracture is one query, not two
    /// screens and a manual intersection.
    /// </summary>
    private IQueryable<Patient> ApplyClinicalFilters(IQueryable<Patient> query, SearchPatientsQuery request)
    {
        if (request.DiagnosisDefinitionId is { } definitionId)
        {
            query = query.Where(p =>
                dbContext.Problems.Any(problem =>
                    problem.PatientId == p.Id && problem.DiagnosisDefinitionId == definitionId)
                || dbContext.Diagnoses.Any(diagnosis =>
                    diagnosis.PatientId == p.Id && diagnosis.DiagnosisDefinitionId == definitionId));
        }

        if (!string.IsNullOrWhiteSpace(request.ConditionSearch))
        {
            var condition = request.ConditionSearch.Trim();

            query = query.Where(p =>
                dbContext.Problems.Any(problem =>
                    problem.PatientId == p.Id && problem.Description.Contains(condition))
                || dbContext.Diagnoses.Any(diagnosis =>
                    diagnosis.PatientId == p.Id && diagnosis.ClinicalText.Contains(condition)));
        }

        if (request.EncounterType is { } encounterType)
        {
            query = query.Where(p =>
                dbContext.Encounters.Any(e => e.PatientId == p.Id && e.EncounterType == encounterType));
        }

        if (request.DepartmentItemId is { } departmentItemId)
        {
            query = query.Where(p =>
                dbContext.Encounters.Any(e => e.PatientId == p.Id && e.DepartmentItemId == departmentItemId));
        }

        if (request.SeenSince is { } seenSince)
        {
            // Compared as a date on the server side: the column is a DateTimeOffset and the SQLite
            // provider the tests run on cannot order or compare one in SQL.
            var since = new DateTimeOffset(seenSince.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

            query = query.Where(p => dbContext.Encounters.Any(e => e.PatientId == p.Id && e.StartedAt >= since));
        }

        if (request.AdmittedOnly)
        {
            query = query.Where(p =>
                dbContext.Admissions.Any(a => a.PatientId == p.Id && a.Status == AdmissionStatus.Active));
        }

        return query;
    }

    public async Task<Result<CursorPagedResult<PatientSearchResultDto>>> Handle(
        SearchPatientsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Patients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            var dateOfBirth = DateOnly.TryParse(search, out var parsedDate) ? parsedDate : (DateOnly?)null;

            query = query.Where(p =>
                p.Mrn.Contains(search) ||
                p.Name.FirstName.Contains(search) ||
                p.Name.LastName.Contains(search) ||
                (p.ArabicName != null && p.ArabicName.Contains(search)) ||
                (p.NationalId != null && p.NationalId.Contains(search)) ||
                (p.PassportNumber != null && p.PassportNumber.Contains(search)) ||
                (p.PhoneNumber != null && p.PhoneNumber.Contains(search)) ||
                (p.SecondaryPhoneNumber != null && p.SecondaryPhoneNumber.Contains(search)) ||
                (dateOfBirth != null && p.DateOfBirth == dateOfBirth));
        }

        query = ApplyClinicalFilters(query, request);

        if (request.AfterId is not null)
        {
            var afterPatient = await dbContext.Patients.AsNoTracking()
                .Where(p => p.Id == request.AfterId)
                .Select(p => new { p.Name.LastName, p.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterPatient is not null)
            {
                query = query.Where(p => p.Name.LastName.CompareTo(afterPatient.LastName) > 0
                    || (p.Name.LastName == afterPatient.LastName && p.Id.CompareTo(afterPatient.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var patients = await query
            .OrderBy(p => p.Name.LastName).ThenBy(p => p.Id)
            .Take(pageSize + 1)
            .Select(p => new
            {
                p.Id,
                p.Mrn,
                p.Name.FirstName,
                p.Name.LastName,
                p.Name.MiddleName,
                p.ArabicName,
                p.DateOfBirth,
                p.BiologicalSex,
                p.PhoneNumber,
                p.NationalId,
                p.IsActive,
                p.IsDeceased,
                p.IsVip,
                p.ConfidentialityLevel,
            })
            .ToListAsync(cancellationToken);

        var hasMore = patients.Count > pageSize;
        var pageRows = hasMore ? patients.Take(pageSize).ToList() : patients;
        var patientIds = pageRows.Select(p => p.Id).ToList();

        var admissions = await (
            from a in dbContext.Admissions.AsNoTracking()
            where patientIds.Contains(a.PatientId) && a.Status == AdmissionStatus.Active
            join ward in dbContext.Wards.AsNoTracking() on a.WardId equals ward.Id
            join bed in dbContext.Beds.AsNoTracking() on a.BedId equals bed.Id
            select new { a.PatientId, WardName = ward.NameEn, BedCode = bed.Code })
            .ToListAsync(cancellationToken);

        var admissionByPatient = admissions
            .GroupBy(a => a.PatientId)
            .ToDictionary(group => group.Key, group => group.First());

        var encounters = await dbContext.Encounters.AsNoTracking()
            .Where(e => patientIds.Contains(e.PatientId))
            .Select(e => new { e.PatientId, e.StartedAt, e.EncounterType })
            .ToListAsync(cancellationToken);

        // Grouped in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        var lastEncounterByPatient = encounters
            .GroupBy(e => e.PatientId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(e => e.StartedAt).First());

        var pageItems = pageRows
            .Select(p =>
            {
                admissionByPatient.TryGetValue(p.Id, out var admission);
                lastEncounterByPatient.TryGetValue(p.Id, out var encounter);

                return new PatientSearchResultDto(
                    p.Id,
                    p.Mrn,
                    p.FirstName,
                    p.LastName,
                    p.MiddleName,
                    p.ArabicName,
                    p.DateOfBirth,
                    p.BiologicalSex.ToString(),
                    p.PhoneNumber,
                    p.NationalId,
                    p.IsActive,
                    p.IsDeceased,
                    p.IsVip,
                    p.ConfidentialityLevel.ToString(),
                    admission is not null,
                    admission?.WardName,
                    admission?.BedCode,
                    encounter?.StartedAt,
                    encounter?.EncounterType.ToString());
            })
            .ToList();

        // The cursor is taken BEFORE redaction, off the Id, which redaction never touches -- paging must
        // not depend on what this particular caller was allowed to see.
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        var confidentialItems = pageItems
            .Where(p => p.ConfidentialityLevel != nameof(PatientConfidentialityLevel.Normal))
            .ToList();

        if (confidentialItems.Count > 0)
        {
            if (!currentUser.HasPermission(PatientDto.RestrictedPermissionCode))
            {
                pageItems = pageItems
                    .Select(p => p.ConfidentialityLevel == nameof(PatientConfidentialityLevel.Normal)
                        ? p
                        : p.WithConfidentialFieldsRedacted())
                    .ToList();
            }
            else
            {
                // One event for the page, naming the patients whose details were actually disclosed --
                // ListGrievancesQueryHandler's shape. Deliberately NOT written when the rows were
                // redacted: an audit trail of non-disclosures buries the disclosures inside it.
                foreach (var item in confidentialItems)
                {
                    await auditService.RecordAsync(
                        ClinicalAuditEventTypes.SensitivePatientChartAccessed,
                        AuditResults.Success,
                        actorUserId: currentUser.UserId,
                        actorUsername: currentUser.Username,
                        patientId: item.Id,
                        entityType: nameof(Patient),
                        entityId: item.Id,
                        metadata: $"{{\"source\":\"SearchPatients\",\"confidentialityLevel\":\"{item.ConfidentialityLevel}\"}}",
                        cancellationToken: cancellationToken);
                }
            }
        }

        return Result.Success(new CursorPagedResult<PatientSearchResultDto>(pageItems, nextCursor));
    }
}
