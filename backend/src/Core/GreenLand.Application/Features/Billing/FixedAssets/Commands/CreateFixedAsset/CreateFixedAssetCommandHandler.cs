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

        FixedAsset asset;

        try
        {
            asset = FixedAsset.Create(
                request.Code, request.Name, request.AssetAccountId, request.AccumulatedDepreciationAccountId, request.DepreciationExpenseAccountId,
                request.AcquisitionDate, request.AcquisitionCost, request.ResidualValue, request.UsefulLifeMonths, request.DepreciationStartDate, request.SerialNumber,
                depreciationMethod: request.DepreciationMethod, totalExpectedUnits: request.TotalExpectedUnits);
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
