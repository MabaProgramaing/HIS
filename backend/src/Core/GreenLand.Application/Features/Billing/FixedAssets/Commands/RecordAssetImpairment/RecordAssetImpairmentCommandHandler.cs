using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;

public sealed class RecordAssetImpairmentCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordAssetImpairmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordAssetImpairmentCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.FixedAssets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<Guid>(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        var impairmentLossAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ImpairmentLossAccountId, cancellationToken);

        if (impairmentLossAccount is null || !impairmentLossAccount.IsPostingAccount || !impairmentLossAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "AssetImpairment.InvalidLossAccount", $"Impairment loss account must be an active posting account (was {(impairmentLossAccount is null ? "not found" : impairmentLossAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("AssetImpairment.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "AssetImpairment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var accumulatedDepreciation = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => e.Amount)
            .SumAsync(cancellationToken);

        var accumulatedImpairment = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => e.Amount)
            .SumAsync(cancellationToken);

        var netBookValue = asset.AcquisitionCost - accumulatedDepreciation - accumulatedImpairment;

        if (request.ImpairmentAmount > netBookValue)
            return Result.Failure<Guid>(Error.Validation(
                "AssetImpairment.ExceedsNetBookValue", $"Impairment amount {request.ImpairmentAmount} cannot exceed the asset's current net book value of {netBookValue}."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.ImpairmentDate,
            request.Description ?? $"Impairment of {asset.Name}",
            sourceType: "AssetImpairment",
            sourceId: null);

        AssetImpairment entry;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.ImpairmentLossAccountId, request.ImpairmentAmount, 0m, baseCurrency.Code, 1m, request.ImpairmentAmount, 0m, companyId: asset.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(asset.AccumulatedDepreciationAccountId, 0m, request.ImpairmentAmount, baseCurrency.Code, 1m, 0m, request.ImpairmentAmount, companyId: asset.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            entry = AssetImpairment.Create(request.FixedAssetId, request.ImpairmentDate, request.ImpairmentAmount, journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AssetImpairment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AssetImpairment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<AssetImpairment>().AddAsync(entry, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
