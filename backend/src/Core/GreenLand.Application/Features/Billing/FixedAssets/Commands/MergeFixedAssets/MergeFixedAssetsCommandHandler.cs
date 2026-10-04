using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;

public sealed class MergeFixedAssetsCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<MergeFixedAssetsCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(MergeFixedAssetsCommand request, CancellationToken cancellationToken)
    {
        var sourceIds = request.SourceFixedAssetIds;
        var sources = await dbContext.FixedAssets.Where(a => sourceIds.Contains(a.Id)).ToListAsync(cancellationToken);

        if (sources.Count != sourceIds.Count)
            return Result.Failure<Guid>(Error.NotFound("FixedAsset.NotFound", "One or more of the source assets was not found."));

        var notActive = sources.FirstOrDefault(a => a.Status != FixedAssetStatus.Active);

        if (notActive is not null)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NotActive", $"Asset '{notActive.Code}' is {notActive.Status}, not Active."));

        var hasHistory = await dbContext.DepreciationEntries.AsNoTracking().AnyAsync(e => sourceIds.Contains(e.FixedAssetId), cancellationToken)
            || await dbContext.AssetImpairments.AsNoTracking().AnyAsync(e => sourceIds.Contains(e.FixedAssetId), cancellationToken)
            || await dbContext.RevaluationEntries.AsNoTracking().AnyAsync(e => sourceIds.Contains(e.FixedAssetId), cancellationToken);

        if (hasHistory)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.HasHistory",
                "One or more of the source assets already has depreciation, impairment, or revaluation history and can no longer be merged."));

        if (sources.Select(a => a.AssetAccountId).Distinct().Count() > 1
            || sources.Select(a => a.AccumulatedDepreciationAccountId).Distinct().Count() > 1
            || sources.Select(a => a.DepreciationExpenseAccountId).Distinct().Count() > 1)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.MergeAccountMismatch", "All source assets must share the same asset, accumulated depreciation, and depreciation expense accounts."));

        if (sources.Select(a => a.DepreciationMethod).Distinct().Count() > 1 || sources[0].DepreciationMethod == DepreciationMethod.UnitsOfProduction)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.MergeMethodMismatch", "Assets can only be merged when they share the same depreciation method, and units-of-production assets cannot be merged."));

        if (sources.Select(a => a.CompanyId).Distinct().Count() > 1)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.MergeCompanyMismatch", "Assets of different companies cannot be merged."));

        var code = request.Code.Trim().ToUpperInvariant();
        var codeTaken = await dbContext.FixedAssets.AsNoTracking().AnyAsync(a => a.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("FixedAsset.CodeTaken", $"Asset code '{code}' is already in use."));

        var mergedCost = sources.Sum(a => a.AcquisitionCost);
        var first = sources[0];

        FixedAsset merged;

        try
        {
            merged = FixedAsset.Create(
                request.Code, request.Name, first.AssetAccountId, first.AccumulatedDepreciationAccountId, first.DepreciationExpenseAccountId,
                request.AcquisitionDate, mergedCost, request.ResidualValue, request.UsefulLifeMonths, request.DepreciationStartDate, request.SerialNumber,
                depreciationMethod: sources[0].DepreciationMethod);

            merged.AssignCompany(first.CompanyId);

            foreach (var source in sources)
                source.MarkMergedInto(merged.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<FixedAsset>().AddAsync(merged, cancellationToken);

        var repository = unitOfWork.Repository<FixedAsset>();
        foreach (var source in sources)
            repository.Update(source);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(merged.Id);
    }
}
