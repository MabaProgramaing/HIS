using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerCurrency;

public sealed class SetCustomerCurrencyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetCustomerCurrencyCommand, Result>
{
    public async Task<Result> Handle(SetCustomerCurrencyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Customer>();
        var customer = await repository.GetByIdAsync(request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."));

        var code = request.CurrencyCode?.Trim().ToUpperInvariant();

        if (code is not null && !await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == code && c.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("Customer.InvalidCurrency", $"Currency '{code}' does not exist or is deactivated."));

        customer.SetCurrency(code);

        repository.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
