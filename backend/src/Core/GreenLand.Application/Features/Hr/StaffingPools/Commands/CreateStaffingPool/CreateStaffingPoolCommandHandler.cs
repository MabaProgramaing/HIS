using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.CreateStaffingPool;

public sealed class CreateStaffingPoolCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateStaffingPoolCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateStaffingPoolCommand request, CancellationToken cancellationToken)
    {
        var pool = StaffingPool.Create(request.Name, request.Description);

        await unitOfWork.Repository<StaffingPool>().AddAsync(pool, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(pool.Id);
    }
}
