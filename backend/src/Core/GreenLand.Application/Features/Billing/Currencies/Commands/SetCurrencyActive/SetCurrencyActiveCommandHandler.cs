using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Currencies.Commands.SetCurrencyActive;

public sealed class SetCurrencyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCurrencyActiveCommand, Result>
{
    public async Task<Result> Handle(SetCurrencyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Currency>();

        var currency = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (currency is null)
            return Result.Failure(Error.NotFound("Currency.NotFound", $"Currency '{request.Id}' was not found."));

        if (request.IsActive)
            currency.Reactivate();
        else
            currency.Deactivate();

        repository.Update(currency);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
