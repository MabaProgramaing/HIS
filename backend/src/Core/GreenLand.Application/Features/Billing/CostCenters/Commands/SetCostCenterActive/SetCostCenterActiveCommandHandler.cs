using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using BillingCostCenter = GreenLand.Domain.Entities.Billing.CostCenter;

namespace GreenLand.Application.Features.Billing.CostCenters.Commands.SetCostCenterActive;

public sealed class SetCostCenterActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCostCenterActiveCommand, Result>
{
    public async Task<Result> Handle(SetCostCenterActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BillingCostCenter>();

        var costCenter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (costCenter is null)
            return Result.Failure(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.Id}' was not found."));

        if (request.IsActive)
            costCenter.Reactivate();
        else
            costCenter.Deactivate();

        repository.Update(costCenter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
