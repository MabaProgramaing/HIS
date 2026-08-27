using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.SetPriceListActive;

public sealed class SetPriceListActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPriceListActiveCommand, Result>
{
    public async Task<Result> Handle(SetPriceListActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PriceList>();
        var priceList = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (priceList is null)
            return Result.Failure(Error.NotFound("PriceList.NotFound", $"Price list '{request.Id}' was not found."));

        if (request.IsActive)
            priceList.Reactivate();
        else
            priceList.Deactivate();

        repository.Update(priceList);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
