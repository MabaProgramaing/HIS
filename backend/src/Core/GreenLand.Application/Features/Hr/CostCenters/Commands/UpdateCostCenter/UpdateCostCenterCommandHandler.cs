using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.UpdateCostCenter;

public sealed class UpdateCostCenterCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCostCenterCommand, Result>
{
    public async Task<Result> Handle(UpdateCostCenterCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CostCenter>();

        var costCenter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (costCenter is null)
            return Result.Failure(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.Id}' was not found."));

        costCenter.Update(request.Name, request.ArabicName);

        repository.Update(costCenter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
