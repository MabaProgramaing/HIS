using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;

public sealed class SplitFixedAssetCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SplitFixedAssetCommand, Result<IReadOnlyList<Guid>>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(SplitFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FixedAsset>();
        var asset = await repository.GetByIdAsync(request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<IReadOnlyList<Guid>>(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation("FixedAsset.NotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        var hasHistory = await dbContext.DepreciationEntries.AsNoTracking().AnyAsync(e => e.FixedAssetId == asset.Id, cancellationToken)
            || await dbContext.AssetImpairments.AsNoTracking().AnyAsync(e => e.FixedAssetId == asset.Id, cancellationToken)
            || await dbContext.RevaluationEntries.AsNoTracking().AnyAsync(e => e.FixedAssetId == asset.Id, cancellationToken);

        if (hasHistory)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "FixedAsset.HasHistory",
                $"Asset '{asset.Code}' already has depreciation, impairment, or revaluation history and can no longer be split."));

        // Each part would need its own share of the expected units, which the split does not ask for.
        if (asset.DepreciationMethod == DepreciationMethod.UnitsOfProduction)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "FixedAsset.SplitUnitsOfProduction", $"Asset '{asset.Code}' depreciates by units of production and cannot be split."));

        var partsCostTotal = request.Parts.Sum(p => p.AcquisitionCost);

        if (partsCostTotal != asset.AcquisitionCost)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "FixedAsset.SplitCostMismatch",
                $"The parts' acquisition costs ({partsCostTotal:0.####}) must sum exactly to the original asset's own acquisition cost ({asset.AcquisitionCost:0.####})."));

        var partCodes = request.Parts.Select(p => p.Code.Trim().ToUpperInvariant()).ToList();

        if (partCodes.Distinct().Count() != partCodes.Count)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation("FixedAsset.CodeTaken", "The parts' asset codes must be distinct from each other."));

        var codeTaken = await dbContext.FixedAssets.AsNoTracking().AnyAsync(a => partCodes.Contains(a.Code), cancellationToken);

        if (codeTaken)
            return Result.Failure<IReadOnlyList<Guid>>(Error.Conflict("FixedAsset.CodeTaken", "One or more of the parts' asset codes is already in use."));

        var children = new List<FixedAsset>();

        try
        {
            foreach (var part in request.Parts)
            {
                var child = FixedAsset.Create(
                    part.Code, part.Name, asset.AssetAccountId, asset.AccumulatedDepreciationAccountId, asset.DepreciationExpenseAccountId,
                    asset.AcquisitionDate, part.AcquisitionCost, part.ResidualValue, part.UsefulLifeMonths, part.DepreciationStartDate,
                    part.SerialNumber, splitFromFixedAssetId: asset.Id, depreciationMethod: asset.DepreciationMethod);

                if (asset.CostCenterId is { } costCenterId)
                    child.TransferToCostCenter(costCenterId);

                child.AssignCompany(asset.CompanyId);

                children.Add(child);
            }

            asset.MarkDisposed();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation("FixedAsset.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation("FixedAsset.InvalidTransition", ex.Message));
        }

        foreach (var child in children)
            await unitOfWork.Repository<FixedAsset>().AddAsync(child, cancellationToken);

        repository.Update(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success<IReadOnlyList<Guid>>(children.Select(c => c.Id).ToList());
    }
}
