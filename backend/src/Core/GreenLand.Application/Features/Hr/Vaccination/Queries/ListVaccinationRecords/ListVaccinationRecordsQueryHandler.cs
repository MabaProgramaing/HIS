using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Vaccination.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.ListVaccinationRecords;

public sealed class ListVaccinationRecordsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListVaccinationRecordsQuery, Result<PagedResult<VaccinationRecordDto>>>
{
    public async Task<Result<PagedResult<VaccinationRecordDto>>> Handle(ListVaccinationRecordsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.VaccinationRecords.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(v => v.EmployeeId == request.EmployeeId);

        var joined =
            from v in query
            join e in dbContext.Employees.AsNoTracking() on v.EmployeeId equals e.Id
            orderby v.DateAdministered descending, v.Id
            select new { v, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new VaccinationRecordDto(
                x.v.Id, x.v.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.v.VaccineName, x.v.DoseNumber,
                x.v.DateAdministered, x.v.AdministeredBy, x.v.BatchLotNumber, x.v.TiterResult,
                x.v.ImmunityStatus == null ? null : x.v.ImmunityStatus.ToString(), x.v.BoosterDueDate, x.v.Notes, x.v.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<VaccinationRecordDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
