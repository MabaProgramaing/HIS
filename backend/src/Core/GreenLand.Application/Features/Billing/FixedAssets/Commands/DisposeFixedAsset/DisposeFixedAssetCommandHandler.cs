using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;

public sealed class DisposeFixedAssetCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DisposeFixedAssetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DisposeFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FixedAsset>();
        var asset = await repository.GetByIdAsync(request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<Guid>(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        var lossAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.LossOnDisposalAccountId, cancellationToken);

        if (lossAccount is null || !lossAccount.IsPostingAccount || !lossAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.InvalidLossAccount", $"Loss on disposal account must be an active posting account (was {(lossAccount is null ? "not found" : lossAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var accumulatedDepreciation = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => e.Amount)
            .SumAsync(cancellationToken);

        var accumulatedImpairment = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => e.Amount)
            .SumAsync(cancellationToken);

        var accumulatedContra = accumulatedDepreciation + accumulatedImpairment;
        var netBookValue = asset.AcquisitionCost - accumulatedContra;

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.DisposalDate,
            request.Description ?? $"Write-off of {asset.Name}",
            sourceType: "FixedAssetDisposal",
            sourceId: null);

        try
        {
            if (accumulatedContra > 0)
                journalEntry.AddLine(JournalEntryLine.Create(asset.AccumulatedDepreciationAccountId, accumulatedContra, 0m, baseCurrency.Code, 1m, accumulatedContra, 0m, companyId: asset.CompanyId));

            if (netBookValue > 0)
                journalEntry.AddLine(JournalEntryLine.Create(request.LossOnDisposalAccountId, netBookValue, 0m, baseCurrency.Code, 1m, netBookValue, 0m, companyId: asset.CompanyId));

            journalEntry.AddLine(JournalEntryLine.Create(asset.AssetAccountId, 0m, asset.AcquisitionCost, baseCurrency.Code, 1m, 0m, asset.AcquisitionCost, companyId: asset.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            asset.MarkDisposed();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FixedAsset.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        repository.Update(asset);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
