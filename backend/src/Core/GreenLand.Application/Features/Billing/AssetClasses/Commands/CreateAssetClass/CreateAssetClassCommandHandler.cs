using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.AssetClasses.Commands.CreateAssetClass;

public sealed class CreateAssetClassCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateAssetClassCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAssetClassCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.AssetClasses.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("AssetClass.CodeTaken", $"Asset class code '{code}' is already in use."));

        var category = await dbContext.AssetCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.AssetCategoryId, cancellationToken);

        if (category is null || !category.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "AssetClass.InvalidCategory", $"Asset category must be active (was {(category is null ? "not found" : category.Code)})."));

        AssetClass entity;

        try
        {
            entity = AssetClass.Create(request.Code, request.Name, request.AssetCategoryId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AssetClass.Invalid", ex.Message));
        }

        await unitOfWork.Repository<AssetClass>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
