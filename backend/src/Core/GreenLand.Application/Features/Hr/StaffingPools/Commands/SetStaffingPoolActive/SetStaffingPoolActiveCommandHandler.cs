using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.SetStaffingPoolActive;

public sealed class SetStaffingPoolActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetStaffingPoolActiveCommand, Result>
{
    public async Task<Result> Handle(SetStaffingPoolActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<StaffingPool>();
        var pool = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (pool is null)
            return Result.Failure(Error.NotFound("StaffingPool.NotFound", $"Staffing pool '{request.Id}' was not found."));

        if (request.IsActive)
            pool.Activate();
        else
            pool.Deactivate();

        repository.Update(pool);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
