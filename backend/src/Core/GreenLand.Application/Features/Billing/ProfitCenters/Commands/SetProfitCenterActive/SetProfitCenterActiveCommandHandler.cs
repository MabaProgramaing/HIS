using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Commands.SetProfitCenterActive;

public sealed class SetProfitCenterActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetProfitCenterActiveCommand, Result>
{
    public async Task<Result> Handle(SetProfitCenterActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ProfitCenter>();

        var profitCenter = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (profitCenter is null)
            return Result.Failure(Error.NotFound("ProfitCenter.NotFound", $"Profit center '{request.Id}' was not found."));

        if (request.IsActive)
            profitCenter.Reactivate();
        else
            profitCenter.Deactivate();

        repository.Update(profitCenter);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
