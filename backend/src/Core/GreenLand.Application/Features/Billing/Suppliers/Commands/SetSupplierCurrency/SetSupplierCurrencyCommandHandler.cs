using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierCurrency;

public sealed class SetSupplierCurrencyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetSupplierCurrencyCommand, Result>
{
    public async Task<Result> Handle(SetSupplierCurrencyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Supplier>();
        var supplier = await repository.GetByIdAsync(request.SupplierId, cancellationToken);

        if (supplier is null)
            return Result.Failure(Error.NotFound("Supplier.NotFound", $"Supplier '{request.SupplierId}' was not found."));

        var code = request.CurrencyCode?.Trim().ToUpperInvariant();

        if (code is not null && !await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == code && c.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("Supplier.InvalidCurrency", $"Currency '{code}' does not exist or is deactivated."));

        supplier.SetCurrency(code);

        repository.Update(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
