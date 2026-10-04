using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.ExchangeRates.Commands.CreateExchangeRate;

public sealed class CreateExchangeRateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateExchangeRateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateExchangeRateCommand request, CancellationToken cancellationToken)
    {
        var currencyCode = request.CurrencyCode.Trim().ToUpperInvariant();

        var currency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Code == currencyCode, cancellationToken);

        if (currency is null)
            return Result.Failure<Guid>(Error.Validation("ExchangeRate.InvalidCurrency", $"Currency '{currencyCode}' does not exist."));

        if (currency.IsBaseCurrency)
            return Result.Failure<Guid>(Error.Validation("ExchangeRate.IsBaseCurrency", "The base currency is always 1:1 with itself and does not need an exchange rate."));

        var alreadyExists = await dbContext.ExchangeRates.AsNoTracking()
            .AnyAsync(r => r.CurrencyCode == currencyCode && r.EffectiveDate == request.EffectiveDate && r.RateType == request.RateType, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict(
                "ExchangeRate.AlreadyExists", $"A {request.RateType} rate for '{currencyCode}' effective {request.EffectiveDate} already exists. Rates are never edited -- add a new one with a later date to correct it."));

        ExchangeRate exchangeRate;

        try
        {
            var rounding = await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
            exchangeRate = ExchangeRate.Create(currencyCode, rounding.ExchangeRate.Round(request.Rate), request.EffectiveDate, request.Source, request.RateType);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ExchangeRate.Invalid", ex.Message));
        }

        await unitOfWork.Repository<ExchangeRate>().AddAsync(exchangeRate, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(exchangeRate.Id);
    }
}
