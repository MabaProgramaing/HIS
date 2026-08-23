using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;

public sealed class CreateUnitOfMeasureCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateUnitOfMeasureCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateUnitOfMeasureCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var exists = await dbContext.UnitsOfMeasure.AsNoTracking().AnyAsync(u => u.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("UnitOfMeasure.CodeTaken", $"UOM code '{code}' is already in use."));

        var uom = UnitOfMeasure.Create(request.Code, request.Name, request.ArabicName);

        await unitOfWork.Repository<UnitOfMeasure>().AddAsync(uom, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(uom.Id);
    }
}
