using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;

/// <summary>Builds and posts a two-line Journal Entry (Dr the bank account's GL account, Cr the
/// caller-chosen offset account) and records the <see cref="BankTransaction"/> in the same call --
/// recording a deposit is itself the source financial event, like a customer payment.</summary>
public sealed class RecordBankDepositCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordBankDepositCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordBankDepositCommand request, CancellationToken cancellationToken)
    {
        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);

        if (bankAccount is null)
            return Result.Failure<Guid>(Error.Validation("BankDeposit.InvalidBankAccount", "The specified bank account does not exist."));

        if (!bankAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation("BankDeposit.InactiveBankAccount", "The specified bank account is deactivated."));

        var offsetAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.OffsetAccountId, cancellationToken);

        if (offsetAccount is null || !offsetAccount.IsPostingAccount || !offsetAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankDeposit.InvalidOffsetAccount", $"Offset account must be an active posting account (was {(offsetAccount is null ? "not found" : offsetAccount.Code)})."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("BankDeposit.NoBaseCurrency", "No base currency is configured yet."));

        // The amount is in the bank account's own currency, converted at the day's (or the given) rate.
        var currency = await DocumentCurrencies.ResolveAsync(dbContext, bankAccount.CurrencyCode, request.ExchangeRate, request.TransactionDate, cancellationToken);

        if (currency.IsFailure)
            return Result.Failure<Guid>(currency.FirstError);

        var (code, rate, baseAmount) = (currency.Value.Currency.Code, currency.Value.Currency.Rate, currency.Value.ToBase(request.Amount));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "BankDeposit.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Deposit to {bankAccount.Name}",
            sourceType: "BankDeposit",
            sourceId: null);

        BankTransaction transaction;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(bankAccount.GlAccountId, request.Amount, 0m, code, rate, baseAmount, 0m, companyId: bankAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, 0m, request.Amount, code, rate, 0m, baseAmount, companyId: bankAccount.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            transaction = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.BankAccountId, BankTransactionType.Deposit, request.Amount, request.TransactionDate,
                request.OffsetAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankDeposit.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankDeposit.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(transaction, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
