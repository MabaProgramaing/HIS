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
/// </summary>
public sealed class SearchPatientsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPatientsQuery, Result<CursorPagedResult<PatientSearchResultDto>>>
{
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

        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<PatientSearchResultDto>(pageItems, nextCursor));
    }
}
