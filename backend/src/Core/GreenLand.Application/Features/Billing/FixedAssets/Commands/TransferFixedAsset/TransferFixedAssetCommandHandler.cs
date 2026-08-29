using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.TransferFixedAsset;

public sealed class TransferFixedAssetCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<TransferFixedAssetCommand, Result>
{
    public async Task<Result> Handle(TransferFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FixedAsset>();
        var asset = await repository.GetByIdAsync(request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure(Error.Validation("FixedAsset.NotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        if (request.CostCenterId is { } costCenterId)
        {
            var costCenter = await dbContext.BillingCostCenters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == costCenterId, cancellationToken);

            if (costCenter is null || !costCenter.IsActive)
                return Result.Failure(Error.Validation(
                    "FixedAsset.InvalidCostCenter", $"Cost center must exist and be active (was {(costCenter is null ? "not found" : costCenter.Code)})."));
        }

        asset.TransferToCostCenter(request.CostCenterId);
        repository.Update(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
