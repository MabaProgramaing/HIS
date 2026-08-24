using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;

public sealed class SearchPatientsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPatientsQuery, Result<CursorPagedResult<PatientDto>>>
{
    public async Task<Result<CursorPagedResult<PatientDto>>> Handle(SearchPatientsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Patients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(p =>
                p.Mrn.Contains(search) ||
                p.Name.FirstName.Contains(search) ||
                p.Name.LastName.Contains(search) ||
                (p.NationalId != null && p.NationalId.Contains(search)));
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
                p.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = patients.Count > pageSize;
        var pageItems = hasMore ? patients.Take(pageSize).ToList() : patients;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<PatientDto>(pageItems, nextCursor));
    }
}
