using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolEligibleDepartment;

public sealed class AddStaffingPoolEligibleDepartmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddStaffingPoolEligibleDepartmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddStaffingPoolEligibleDepartmentCommand request, CancellationToken cancellationToken)
    {
        var pool = await unitOfWork.Repository<StaffingPool>().GetByIdAsync(request.StaffingPoolId, cancellationToken);

        if (pool is null)
            return Result.Failure<Guid>(Error.NotFound("StaffingPool.NotFound", $"Staffing pool '{request.StaffingPoolId}' was not found."));

        var orgUnitExists = await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken);

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.Validation("StaffingPool.InvalidOrgUnit", "The specified org unit does not exist."));

        var alreadyEligible = await dbContext.StaffingPoolEligibleDepartments.AsNoTracking()
            .AnyAsync(d => d.StaffingPoolId == request.StaffingPoolId && d.OrgUnitId == request.OrgUnitId, cancellationToken);

        if (alreadyEligible)
            return Result.Failure<Guid>(Error.Conflict("StaffingPool.AlreadyEligible", "This org unit is already an eligible department for this staffing pool."));

        var eligibleDepartment = StaffingPoolEligibleDepartment.Create(request.StaffingPoolId, request.OrgUnitId);

        await unitOfWork.Repository<StaffingPoolEligibleDepartment>().AddAsync(eligibleDepartment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(eligibleDepartment.Id);
    }
}
