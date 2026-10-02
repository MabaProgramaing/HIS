using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Commands.CreateCustomDimension;

public sealed class CreateCustomDimensionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCustomDimensionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCustomDimensionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.CustomDimensions.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("CustomDimension.CodeTaken", $"Custom dimension code '{code}' is already in use."));

        var entity = CustomDimension.Create(request.Code, request.Name);

        await unitOfWork.Repository<CustomDimension>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
