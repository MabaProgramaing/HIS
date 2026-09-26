using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Vaccination.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.GetExpiringVaccinations;

public sealed class GetExpiringVaccinationsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetExpiringVaccinationsQuery, Result<PagedResult<VaccinationRecordDto>>>
{
    public async Task<Result<PagedResult<VaccinationRecordDto>>> Handle(GetExpiringVaccinationsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var query = dbContext.VaccinationRecords.AsNoTracking()
            .Where(v => v.BoosterDueDate != null && v.BoosterDueDate >= today && v.BoosterDueDate <= horizon);

        var joined =
            from v in query
            join e in dbContext.Employees.AsNoTracking() on v.EmployeeId equals e.Id
            orderby v.BoosterDueDate, v.Id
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
