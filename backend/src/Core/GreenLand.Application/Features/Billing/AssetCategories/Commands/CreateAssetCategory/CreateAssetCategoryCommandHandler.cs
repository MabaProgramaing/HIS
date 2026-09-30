using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.AssetCategories.Commands.CreateAssetCategory;

public sealed class CreateAssetCategoryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateAssetCategoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAssetCategoryCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.AssetCategories.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("AssetCategory.CodeTaken", $"Asset category code '{code}' is already in use."));

        var entity = AssetCategory.Create(request.Code, request.Name);

        await unitOfWork.Repository<AssetCategory>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
