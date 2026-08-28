using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.CreateSupplier;

public sealed class CreateSupplierCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSupplierCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.BillingSuppliers.AsNoTracking().AnyAsync(s => s.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Supplier.CodeTaken", $"Supplier code '{code}' is already in use."));

        Supplier supplier;

        try
        {
            supplier = Supplier.Create(request.Code, request.Name, request.Email, request.PaymentTermsDays);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Supplier.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Supplier>().AddAsync(supplier, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(supplier.Id);
    }
}
