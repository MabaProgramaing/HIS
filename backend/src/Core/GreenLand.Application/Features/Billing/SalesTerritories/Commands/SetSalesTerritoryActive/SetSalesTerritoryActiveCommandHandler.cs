using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Commands.SetSalesTerritoryActive;

public sealed class SetSalesTerritoryActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetSalesTerritoryActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalesTerritoryActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalesTerritory>();
        var territory = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (territory is null)
            return Result.Failure(Error.NotFound("SalesTerritory.NotFound", $"Sales territory '{request.Id}' was not found."));

        if (request.IsActive)
            territory.Reactivate();
        else
            territory.Deactivate();

        repository.Update(territory);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
