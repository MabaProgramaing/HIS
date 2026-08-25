using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Currencies.Commands.CreateCurrency;

public sealed class CreateCurrencyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCurrencyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCurrencyCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Currency.CodeTaken", $"Currency code '{code}' is already in use."));

        if (request.IsBaseCurrency)
        {
            // Never silently flip another row's flag (spec §157 Never Allow Silent Financial
            // Mutation) -- the caller must deactivate the existing base currency first.
            var baseCurrencyExists = await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.IsBaseCurrency, cancellationToken);

            if (baseCurrencyExists)
                return Result.Failure<Guid>(Error.Conflict("Currency.BaseCurrencyExists", "A base currency is already configured. Deactivate it before adding another."));
        }

        var currency = Currency.Create(request.Code, request.Name, request.Symbol, request.DecimalPlaces, request.IsBaseCurrency);

        await unitOfWork.Repository<Currency>().AddAsync(currency, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(currency.Id);
    }
}
