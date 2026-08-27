using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.EmployeePreferences.Queries.GetOrgUnitEmployeePreferences;

public sealed class GetOrgUnitEmployeePreferencesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrgUnitEmployeePreferencesQuery, Result<List<EmployeePreferenceDto>>>
{
    public async Task<Result<List<EmployeePreferenceDto>>> Handle(GetOrgUnitEmployeePreferencesQuery request, CancellationToken cancellationToken)
    {
        var orgUnitExists = await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken);

        if (!orgUnitExists)
            return Result.Failure<List<EmployeePreferenceDto>>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        var employeeIds = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            where p.OrgUnitId == request.OrgUnitId
            select e.Id)
            .ToListAsync(cancellationToken);

        var results = await EmployeePreferenceReader.GetForEmployeesAsync(dbContext, employeeIds, cancellationToken);

        return Result.Success(results);
    }
}
