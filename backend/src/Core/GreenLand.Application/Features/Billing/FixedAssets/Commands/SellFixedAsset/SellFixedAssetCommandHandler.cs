using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;

public sealed class SellFixedAssetCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SellFixedAssetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SellFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FixedAsset>();
        var asset = await repository.GetByIdAsync(request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<Guid>(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        var proceedsAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ProceedsAccountId, cancellationToken);

        if (proceedsAccount is null || !proceedsAccount.IsPostingAccount || !proceedsAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.InvalidProceedsAccount", $"Proceeds account must be an active posting account (was {(proceedsAccount is null ? "not found" : proceedsAccount.Code)})."));

        var gainOrLossAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.GainOrLossAccountId, cancellationToken);

        if (gainOrLossAccount is null || !gainOrLossAccount.IsPostingAccount || !gainOrLossAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.InvalidGainOrLossAccount", $"Gain/loss account must be an active posting account (was {(gainOrLossAccount is null ? "not found" : gainOrLossAccount.Code)})."));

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
        var gainOrLoss = request.SaleProceeds - netBookValue;

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.DisposalDate,
            request.Description ?? $"Sale of {asset.Name}",
            sourceType: "FixedAssetSale",
            sourceId: null);

        try
        {
            if (request.SaleProceeds > 0)
                journalEntry.AddLine(JournalEntryLine.Create(request.ProceedsAccountId, request.SaleProceeds, 0m, baseCurrency.Code, 1m, request.SaleProceeds, 0m, companyId: asset.CompanyId));

            if (accumulatedContra > 0)
                journalEntry.AddLine(JournalEntryLine.Create(asset.AccumulatedDepreciationAccountId, accumulatedContra, 0m, baseCurrency.Code, 1m, accumulatedContra, 0m, companyId: asset.CompanyId));

            if (gainOrLoss > 0)
                journalEntry.AddLine(JournalEntryLine.Create(request.GainOrLossAccountId, 0m, gainOrLoss, baseCurrency.Code, 1m, 0m, gainOrLoss, companyId: asset.CompanyId));
            else if (gainOrLoss < 0)
                journalEntry.AddLine(JournalEntryLine.Create(request.GainOrLossAccountId, -gainOrLoss, 0m, baseCurrency.Code, 1m, -gainOrLoss, 0m, companyId: asset.CompanyId));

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
