using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolMember;

public sealed class AddStaffingPoolMemberCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddStaffingPoolMemberCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddStaffingPoolMemberCommand request, CancellationToken cancellationToken)
    {
        var pool = await unitOfWork.Repository<StaffingPool>().GetByIdAsync(request.StaffingPoolId, cancellationToken);

        if (pool is null)
            return Result.Failure<Guid>(Error.NotFound("StaffingPool.NotFound", $"Staffing pool '{request.StaffingPoolId}' was not found."));

        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("StaffingPool.InvalidEmployee", "The specified employee does not exist."));

        var alreadyActiveMember = await dbContext.StaffingPoolMembers.AsNoTracking()
            .AnyAsync(m => m.StaffingPoolId == request.StaffingPoolId && m.EmployeeId == request.EmployeeId && m.IsActive, cancellationToken);

        if (alreadyActiveMember)
            return Result.Failure<Guid>(Error.Conflict("StaffingPool.AlreadyMember", "This employee is already an active member of this staffing pool."));

        var member = StaffingPoolMember.Create(request.StaffingPoolId, request.EmployeeId, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<StaffingPoolMember>().AddAsync(member, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(member.Id);
    }
}
