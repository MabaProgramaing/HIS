using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.CreateSupplier;

public sealed class CreateSupplierCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSupplierCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var exists = await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("Supplier.CodeTaken", $"Supplier code '{code}' is already in use."));

        var supplier = Supplier.Create(request.Code, request.Name, request.ContactEmail, request.ContactPhone, request.ArabicName);

        await unitOfWork.Repository<Supplier>().AddAsync(supplier, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(supplier.Id);
    }
}
