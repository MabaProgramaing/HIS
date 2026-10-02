using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BusinessUnits.Commands.CreateBusinessUnit;

public sealed class CreateBusinessUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBusinessUnitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBusinessUnitCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.BusinessUnits.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("BusinessUnit.CodeTaken", $"Business unit code '{code}' is already in use."));

        var entity = BusinessUnit.Create(request.Code, request.Name);

        await unitOfWork.Repository<BusinessUnit>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
