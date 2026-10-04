using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;

public sealed class RunDepreciationCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RunDepreciationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RunDepreciationCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.FixedAssets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<Guid>(Error.Validation("Depreciation.InvalidAsset", "The specified asset does not exist."));

        if (asset.Status != FixedAssetStatus.Active)
            return Result.Failure<Guid>(Error.Validation("Depreciation.AssetNotActive", $"Asset '{asset.Code}' is {asset.Status}, not Active."));

        var alreadyRun = await dbContext.DepreciationEntries.AsNoTracking()
            .AnyAsync(e => e.FixedAssetId == request.FixedAssetId && e.PeriodEndDate == request.PeriodEndDate, cancellationToken);

        if (alreadyRun)
            return Result.Failure<Guid>(Error.Conflict("Depreciation.AlreadyRun", $"Depreciation for '{asset.Code}' has already been run for {request.PeriodEndDate}."));

        var history = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => new { e.Amount, e.Units })
            .ToListAsync(cancellationToken);

        var accumulatedSoFar = history.Sum(e => e.Amount);

        var accumulatedImpairment = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .Select(e => e.Amount)
            .SumAsync(cancellationToken);

        // An impairment already wrote part of the book value off outside the systematic depreciation
        // schedule, so it counts against the same remaining-depreciable ceiling as depreciation
        // already run -- otherwise depreciation could keep charging past the asset's real net book
        // value down toward (or below) its residual value.
        var remainingDepreciable = asset.AcquisitionCost - asset.ResidualValue - accumulatedSoFar - accumulatedImpairment;

        if (remainingDepreciable <= 0)
            return Result.Failure<Guid>(Error.Validation("Depreciation.FullyDepreciated", $"Asset '{asset.Code}' is already fully depreciated down to its residual value."));

        var calculated = DepreciationCalculator.Next(
            asset, accumulatedSoFar, accumulatedImpairment, history.Count, request.UnitsProduced, history.Sum(e => e.Units ?? 0m));

        if (calculated.Problem is not null)
            return Result.Failure<Guid>(Error.Validation("Depreciation.Invalid", calculated.Problem));

        var amount = calculated.Amount;

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("Depreciation.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "Depreciation.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PeriodEndDate,
            $"Depreciation of {asset.Name} for period ending {request.PeriodEndDate}",
            sourceType: "Depreciation",
            sourceId: null);

        DepreciationEntry entry;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(asset.DepreciationExpenseAccountId, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: asset.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(asset.AccumulatedDepreciationAccountId, 0m, amount, baseCurrency.Code, 1m, 0m, amount, companyId: asset.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            entry = DepreciationEntry.Create(
                request.FixedAssetId, request.PeriodEndDate, amount, journalEntry.Id,
                asset.DepreciationMethod == DepreciationMethod.UnitsOfProduction ? request.UnitsProduced : null);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Depreciation.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Depreciation.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<DepreciationEntry>().AddAsync(entry, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
