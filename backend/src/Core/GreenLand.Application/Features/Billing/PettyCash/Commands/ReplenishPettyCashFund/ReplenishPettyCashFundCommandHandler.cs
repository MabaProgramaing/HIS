using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.ReplenishPettyCashFund;

public sealed class ReplenishPettyCashFundCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReplenishPettyCashFundCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReplenishPettyCashFundCommand request, CancellationToken cancellationToken)
    {
        var fund = await dbContext.PettyCashFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == request.FundId, cancellationToken);

        if (fund is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.InvalidFund", "The specified petty cash fund does not exist."));

        if (!fund.IsActive)
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.InactiveFund", "The specified petty cash fund is deactivated."));

        var sourceAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.SourceAccountId, cancellationToken);

        if (sourceAccount is null || !sourceAccount.IsPostingAccount || !sourceAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashReplenishment.InvalidSourceAccount", $"Source account must be an active posting account (was {(sourceAccount is null ? "not found" : sourceAccount.Code)})."));

        var outstandingExpenses = await dbContext.PettyCashTransactions
            .Where(t => t.FundId == request.FundId && t.Type == PettyCashTransactionType.Expense && t.ReplenishmentTransactionId == null)
            .ToListAsync(cancellationToken);

        if (outstandingExpenses.Count == 0)
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.NothingOutstanding", "There are no outstanding expenses to replenish."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashReplenishment.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var totalAmount = outstandingExpenses.Sum(e => e.Amount);
        var byExpenseAccount = outstandingExpenses.GroupBy(e => e.ExpenseAccountId!.Value).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Replenishment of {fund.Name}",
            sourceType: "PettyCashReplenishment",
            sourceId: null);

        PettyCashTransaction replenishment;

        try
        {
            foreach (var (expenseAccountId, amount) in byExpenseAccount)
                journalEntry.AddLine(JournalEntryLine.Create(expenseAccountId, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: fund.CompanyId));

            journalEntry.AddLine(JournalEntryLine.Create(request.SourceAccountId, 0m, totalAmount, baseCurrency.Code, 1m, 0m, totalAmount, companyId: fund.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            replenishment = PettyCashTransaction.CreatePosted(
                id => $"PCR-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FundId, PettyCashTransactionType.Replenishment, totalAmount, request.TransactionDate,
                request.SourceAccountId, journalEntry.Id, request.Description);

            foreach (var expense in outstandingExpenses)
                expense.MarkReplenished(replenishment.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashReplenishment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<PettyCashTransaction>().AddAsync(replenishment, cancellationToken);

        foreach (var expense in outstandingExpenses)
            unitOfWork.Repository<PettyCashTransaction>().Update(expense);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(replenishment.Id);
    }
}
