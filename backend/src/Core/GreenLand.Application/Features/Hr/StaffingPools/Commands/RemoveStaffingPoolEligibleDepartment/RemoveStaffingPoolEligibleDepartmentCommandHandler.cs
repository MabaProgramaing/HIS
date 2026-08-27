using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolEligibleDepartment;

public sealed class RemoveStaffingPoolEligibleDepartmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveStaffingPoolEligibleDepartmentCommand, Result>
{
    public async Task<Result> Handle(RemoveStaffingPoolEligibleDepartmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<StaffingPoolEligibleDepartment>();
        var eligibleDepartment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (eligibleDepartment is null)
            return Result.Failure(Error.NotFound("StaffingPoolEligibleDepartment.NotFound", $"Staffing pool eligible department '{request.Id}' was not found."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
