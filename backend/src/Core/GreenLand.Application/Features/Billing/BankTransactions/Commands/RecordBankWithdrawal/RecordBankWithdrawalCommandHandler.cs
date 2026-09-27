using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankWithdrawal;

/// <summary>Mirrors <c>RecordBankDepositCommandHandler</c> with the two Journal Entry lines'
/// debit/credit swapped -- money is leaving the bank account here instead of entering it.</summary>
public sealed class RecordBankWithdrawalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordBankWithdrawalCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordBankWithdrawalCommand request, CancellationToken cancellationToken)
    {
        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);

        if (bankAccount is null)
            return Result.Failure<Guid>(Error.Validation("BankWithdrawal.InvalidBankAccount", "The specified bank account does not exist."));

        if (!bankAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation("BankWithdrawal.InactiveBankAccount", "The specified bank account is deactivated."));

        var offsetAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.OffsetAccountId, cancellationToken);

        if (offsetAccount is null || !offsetAccount.IsPostingAccount || !offsetAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankWithdrawal.InvalidOffsetAccount", $"Offset account must be an active posting account (was {(offsetAccount is null ? "not found" : offsetAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("BankWithdrawal.NoBaseCurrency", "No base currency is configured yet."));

        // The amount is in the bank account's own currency, converted at the day's (or the given) rate.
        var currency = await DocumentCurrencies.ResolveAsync(dbContext, bankAccount.CurrencyCode, request.ExchangeRate, request.TransactionDate, cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var (code, rate, baseAmount) = (currency.Value.Currency.Code, currency.Value.Currency.Rate, currency.Value.ToBase(request.Amount));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "BankWithdrawal.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Withdrawal from {bankAccount.Name}",
            sourceType: "BankWithdrawal",
            sourceId: null);

        BankTransaction transaction;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, request.Amount, 0m, code, rate, baseAmount, 0m, companyId: bankAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(bankAccount.GlAccountId, 0m, request.Amount, code, rate, 0m, baseAmount, companyId: bankAccount.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            transaction = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.BankAccountId, BankTransactionType.Withdrawal, request.Amount, request.TransactionDate,
                request.OffsetAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankWithdrawal.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankWithdrawal.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(transaction, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
