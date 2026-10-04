using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;

public sealed class FundPettyCashCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<FundPettyCashCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(FundPettyCashCommand request, CancellationToken cancellationToken)
    {
        var fund = await dbContext.PettyCashFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == request.FundId, cancellationToken);

        if (fund is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashFunding.InvalidFund", "The specified petty cash fund does not exist."));

        if (!fund.IsActive)
            return Result.Failure<Guid>(Error.Validation("PettyCashFunding.InactiveFund", "The specified petty cash fund is deactivated."));

        var sourceAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.SourceAccountId, cancellationToken);

        if (sourceAccount is null || !sourceAccount.IsPostingAccount || !sourceAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashFunding.InvalidSourceAccount", $"Source account must be an active posting account (was {(sourceAccount is null ? "not found" : sourceAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashFunding.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashFunding.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Funding of {fund.Name}",
            sourceType: "PettyCashFunding",
            sourceId: null);

        PettyCashTransaction transaction;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(fund.FundAccountId, request.Amount, 0m, baseCurrency.Code, 1m, request.Amount, 0m, companyId: fund.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(request.SourceAccountId, 0m, request.Amount, baseCurrency.Code, 1m, 0m, request.Amount, companyId: fund.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            transaction = PettyCashTransaction.CreatePosted(
                id => $"PCF-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FundId, PettyCashTransactionType.Funding, request.Amount, request.TransactionDate,
                request.SourceAccountId, journalEntry.Id, request.Description);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashFunding.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashFunding.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<PettyCashTransaction>().AddAsync(transaction, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
