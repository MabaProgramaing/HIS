using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.GetStaffingPoolById;

public sealed class GetStaffingPoolByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStaffingPoolByIdQuery, Result<StaffingPoolDetailDto>>
{
    public async Task<Result<StaffingPoolDetailDto>> Handle(GetStaffingPoolByIdQuery request, CancellationToken cancellationToken)
    {
        var pool = await dbContext.StaffingPools.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (pool is null)
            return Result.Failure<StaffingPoolDetailDto>(Error.NotFound("StaffingPool.NotFound", $"Staffing pool '{request.Id}' was not found."));

        var members = await (
            from m in dbContext.StaffingPoolMembers.AsNoTracking()
            where m.StaffingPoolId == request.Id
            join e in dbContext.Employees.AsNoTracking() on m.EmployeeId equals e.Id
            select new StaffingPoolMemberDto(m.Id, m.StaffingPoolId, m.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, m.JoinedAt, m.IsActive))
            .ToListAsync(cancellationToken);

        var eligibleDepartments = await (
            from d in dbContext.StaffingPoolEligibleDepartments.AsNoTracking()
            where d.StaffingPoolId == request.Id
            join u in dbContext.OrgUnits.AsNoTracking() on d.OrgUnitId equals u.Id
            select new StaffingPoolEligibleDepartmentDto(d.Id, d.StaffingPoolId, d.OrgUnitId, u.Name))
            .ToListAsync(cancellationToken);

        return Result.Success(new StaffingPoolDetailDto(
            pool.Id, pool.Name, pool.Description, pool.IsActive, pool.CreatedAt, members, eligibleDepartments));
    }
}
