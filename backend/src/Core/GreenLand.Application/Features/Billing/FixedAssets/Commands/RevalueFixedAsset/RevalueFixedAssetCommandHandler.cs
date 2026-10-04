using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;

public sealed class RevalueFixedAssetCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RevalueFixedAssetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RevalueFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FixedAsset>();
        var asset = await repository.GetByIdAsync(request.FixedAssetId, cancellationToken);

        if (asset is null)
            return Result.Failure<Guid>(Error.NotFound("FixedAsset.NotFound", $"Fixed asset '{request.FixedAssetId}' was not found."));

        var revaluationAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.RevaluationAccountId, cancellationToken);

        if (revaluationAccount is null || !revaluationAccount.IsPostingAccount || !revaluationAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.InvalidRevaluationAccount", $"Revaluation account must be an active posting account (was {(revaluationAccount is null ? "not found" : revaluationAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("FixedAsset.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "FixedAsset.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var amount = Math.Abs(request.AdjustmentAmount);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.RevaluationDate,
            request.Description ?? $"Revaluation of {asset.Name}",
            sourceType: "AssetRevaluation",
            sourceId: null);

        RevaluationEntry entry;

        try
        {
            if (request.AdjustmentAmount > 0)
            {
                journalEntry.AddLine(JournalEntryLine.Create(asset.AssetAccountId, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: asset.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(request.RevaluationAccountId, 0m, amount, baseCurrency.Code, 1m, 0m, amount, companyId: asset.CompanyId));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.RevaluationAccountId, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: asset.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(asset.AssetAccountId, 0m, amount, baseCurrency.Code, 1m, 0m, amount, companyId: asset.CompanyId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            asset.Revalue(request.AdjustmentAmount);

            entry = RevaluationEntry.Create(request.FixedAssetId, request.RevaluationDate, request.AdjustmentAmount, journalEntry.Id);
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
        await unitOfWork.Repository<RevaluationEntry>().AddAsync(entry, cancellationToken);
        repository.Update(asset);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
