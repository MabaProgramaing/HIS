using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.SetCostCenterActive;

public sealed class SetCostCenterActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCostCenterActiveCommand, Result>
{
    public async Task<Result> Handle(SetCostCenterActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CostCenter>();

        var costCenter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (costCenter is null)
            return Result.Failure(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.Id}' was not found."));

        if (request.IsActive)
            costCenter.Activate();
        else
            costCenter.Deactivate();

        repository.Update(costCenter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
