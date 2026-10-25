using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;

/// <summary>Accumulated depreciation, accumulated impairment, and net book value are all derived by
/// summing each asset's own <c>DepreciationEntry</c> and <c>AssetImpairment</c> ledgers, never
/// stored -- materialized then aggregated in memory rather than a GroupBy translated to SQL, the
/// same reasoning behind every other reporting handler's pattern this session. Net book value is
/// acquisition cost less both accumulated depreciation and accumulated impairment.</summary>
public sealed class ListFixedAssetsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFixedAssetsQuery, Result<IReadOnlyList<FixedAssetDto>>>
{
    public async Task<Result<IReadOnlyList<FixedAssetDto>>> Handle(ListFixedAssetsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.FixedAssets.AsNoTracking().AsQueryable();

        if (request.CompanyId is { } companyId)
            query = query.Where(a => a.CompanyId == companyId);

        var assets = await query.OrderBy(a => a.Code).ToListAsync(cancellationToken);

        var accountIds = assets.SelectMany(a => new[] { a.AssetAccountId, a.AccumulatedDepreciationAccountId, a.DepreciationExpenseAccountId }).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Code, cancellationToken);

        var assetIds = assets.Select(a => a.Id).ToList();
        var entries = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => assetIds.Contains(e.FixedAssetId))
            .Select(e => new { e.FixedAssetId, e.Amount })
            .ToListAsync(cancellationToken);

        var periodsRunByAsset = entries.GroupBy(e => e.FixedAssetId).ToDictionary(g => g.Key, g => g.Count());

        var accumulatedByAsset = entries.GroupBy(e => e.FixedAssetId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        var impairments = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => assetIds.Contains(e.FixedAssetId))
            .Select(e => new { e.FixedAssetId, e.Amount })
            .ToListAsync(cancellationToken);

        var impairedByAsset = impairments.GroupBy(e => e.FixedAssetId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        var costCenterIds = assets.Where(a => a.CostCenterId is not null).Select(a => a.CostCenterId!.Value).Distinct().ToList();
        var costCentersById = await dbContext.BillingCostCenters.AsNoTracking()
            .Where(c => costCenterIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var categoryIds = assets.Where(a => a.AssetCategoryId is not null).Select(a => a.AssetCategoryId!.Value).Distinct().ToList();
        var categoriesById = await dbContext.AssetCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var classIds = assets.Where(a => a.AssetClassId is not null).Select(a => a.AssetClassId!.Value).Distinct().ToList();
        var classesById = await dbContext.AssetClasses.AsNoTracking()
            .Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var dtos = assets.Select(a =>
        {
            var accumulated = accumulatedByAsset.GetValueOrDefault(a.Id);
            var impaired = impairedByAsset.GetValueOrDefault(a.Id);
            return new FixedAssetDto(
                a.Id, a.Code, a.Name, a.SerialNumber,
                a.CostCenterId, a.CostCenterId is { } costCenterId ? costCentersById[costCenterId] : null,
                a.AssetCategoryId, a.AssetCategoryId is { } categoryId ? categoriesById[categoryId] : null,
                a.AssetClassId, a.AssetClassId is { } classId ? classesById[classId] : null,
                a.AssetAccountId, accountsById[a.AssetAccountId],
                a.AccumulatedDepreciationAccountId, accountsById[a.AccumulatedDepreciationAccountId],
                a.DepreciationExpenseAccountId, accountsById[a.DepreciationExpenseAccountId],
                a.AcquisitionDate, a.AcquisitionCost, a.ResidualValue, a.UsefulLifeMonths,
                a.DepreciationMethod.ToString(), a.DepreciationStartDate, a.Status.ToString(),
                a.MonthlyDepreciationAmount, accumulated, impaired, a.AcquisitionCost - accumulated - impaired,
                a.SplitFromFixedAssetId, a.MergedIntoFixedAssetId,
                a.TotalExpectedUnits,
                // What the next run would charge; unknowable for units-of-production, which depends on the period's use.
                a.Status == FixedAssetStatus.Active && a.DepreciationMethod != DepreciationMethod.UnitsOfProduction
                    ? DepreciationCalculator.Next(a, accumulated, impaired, periodsRunByAsset.GetValueOrDefault(a.Id)).Amount
                    : null, a.CompanyId);
        }).ToList();

        return Result.Success<IReadOnlyList<FixedAssetDto>>(dtos);
    }
}
