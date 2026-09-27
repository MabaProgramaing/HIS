using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;

public sealed class CreateFixedAssetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFixedAssetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.FixedAssets.AsNoTracking().AnyAsync(a => a.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("FixedAsset.CodeTaken", $"Asset code '{code}' is already in use."));

        var accountIds = new[] { request.AssetAccountId, request.AccumulatedDepreciationAccountId, request.DepreciationExpenseAccountId };
        var accounts = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var accountId in accountIds.Distinct())
        {
            if (!accounts.TryGetValue(accountId, out var account) || !account.IsPostingAccount || !account.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "FixedAsset.InvalidAccount", $"Every account must be an active posting account (problem: {(accounts.TryGetValue(accountId, out var found) ? found.Code : accountId.ToString())})."));
        }

        var assetCategoryId = request.AssetCategoryId;
        var assetClassId = request.AssetClassId;

        if (assetClassId is { } classId)
        {
            var assetClass = await dbContext.AssetClasses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);

            if (assetClass is null || !assetClass.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "FixedAsset.InvalidAssetClass", $"Asset class must be active (was {(assetClass is null ? "not found" : assetClass.Code)})."));

            if (assetCategoryId is not null && assetCategoryId != assetClass.AssetCategoryId)
                return Result.Failure<Guid>(Error.Validation(
                    "FixedAsset.CategoryClassMismatch", "The specified asset class does not belong to the specified asset category."));

            // A class implies its own category -- filling it in here means a class alone is enough,
            // matching the same convenience PostingRuleResolver's own optional-side fallback gives.
            assetCategoryId = assetClass.AssetCategoryId;
        }
        else if (assetCategoryId is { } categoryId)
        {
            var category = await dbContext.AssetCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId, cancellationToken);

            if (category is null || !category.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "FixedAsset.InvalidAssetCategory", $"Asset category must be active (was {(category is null ? "not found" : category.Code)})."));
        }

        FixedAsset asset;

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        try
        {
            asset = FixedAsset.Create(
                request.Code, request.Name, request.AssetAccountId, request.AccumulatedDepreciationAccountId, request.DepreciationExpenseAccountId,
                request.AcquisitionDate, request.AcquisitionCost, request.ResidualValue, request.UsefulLifeMonths, request.DepreciationStartDate, request.SerialNumber,
                depreciationMethod: request.DepreciationMethod, totalExpectedUnits: request.TotalExpectedUnits,
                assetCategoryId: assetCategoryId, assetClassId: assetClassId);

            asset.AssignCompany(request.CompanyId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.Invalid", ex.Message));
        }

        await unitOfWork.Repository<FixedAsset>().AddAsync(asset, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(asset.Id);
    }
}
