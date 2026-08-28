using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.CreatePriceList;

public sealed class CreatePriceListCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePriceListCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePriceListCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.PriceLists.AsNoTracking().AnyAsync(p => p.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("PriceList.CodeTaken", $"Price list code '{code}' is already in use."));

        var currency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CurrencyId, cancellationToken);

        if (currency is null)
            return Result.Failure<Guid>(Error.Validation("PriceList.InvalidCurrency", "The specified currency does not exist."));

        PriceList priceList;

        try
        {
            priceList = PriceList.Create(request.Code, request.Name, request.CurrencyId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PriceList.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PriceList>().AddAsync(priceList, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(priceList.Id);
    }
}
