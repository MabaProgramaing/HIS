using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;

public sealed class RecordBankTransferCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordBankTransferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordBankTransferCommand request, CancellationToken cancellationToken)
    {
        var fromAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.FromBankAccountId, cancellationToken);

        if (fromAccount is null || !fromAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.InvalidFromAccount", $"Source bank account must exist and be active (was {(fromAccount is null ? "not found" : fromAccount.Code)})."));

        var toAccount = await dbContext.BankAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ToBankAccountId, cancellationToken);

        if (toAccount is null || !toAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.InvalidToAccount", $"Destination bank account must exist and be active (was {(toAccount is null ? "not found" : toAccount.Code)})."));

        if (request.FromBankAccountId == request.ToBankAccountId)
            return Result.Failure<Guid>(Error.Validation("BankTransfer.SameAccount", "The source and destination bank accounts must be different."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("BankTransfer.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        if (fromAccount.CompanyId != toAccount.CompanyId)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.DifferentCompanies",
                "The two bank accounts belong to different companies -- record it as an intercompany loan or settlement instead."));

        // What left the source, in its currency, sets the transfer's base value; the destination receives it in its own
        // currency -- the same amount between accounts of one currency, the stated amount between two.
        var fromCurrency = await DocumentCurrencies.ResolveAsync(dbContext, fromAccount.CurrencyCode, request.ExchangeRate, request.TransactionDate, cancellationToken);

        if (fromCurrency.IsFailure)
            return Result.Failure<Guid>(fromCurrency.FirstError);

        var sameCurrency = (fromAccount.CurrencyCode ?? baseCurrency.Code) == (toAccount.CurrencyCode ?? baseCurrency.Code);

        if (!sameCurrency && request.ToAmount is not > 0)
            return Result.Failure<Guid>(Error.Validation(
                "BankTransfer.ToAmountRequired", "The accounts hold different currencies -- give the amount that arrived in the destination account's currency."));

        var toAmount = sameCurrency ? request.Amount : request.ToAmount!.Value;
        // Into a base-currency account, what arrived is the base value itself; otherwise what left, converted.
        var baseAmount = !sameCurrency && toAccount.CurrencyCode is null ? toAmount : fromCurrency.Value.ToBase(request.Amount);
        var toCode = toAccount.CurrencyCode ?? baseCurrency.Code;
        var toRate = toAccount.CurrencyCode is null ? 1m : Math.Round(baseAmount / toAmount, 8, MidpointRounding.AwayFromZero);
        var fromRate = fromAccount.CurrencyCode is null ? 1m : Math.Round(baseAmount / request.Amount, 8, MidpointRounding.AwayFromZero);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"Transfer from {fromAccount.Name} to {toAccount.Name}",
            sourceType: "BankTransfer",
            sourceId: null);

        BankTransaction outbound;
        BankTransaction inbound;

        try
        {
            journalEntry.AddLine(JournalEntryLine.Create(toAccount.GlAccountId, toAmount, 0m, toCode, toRate, baseAmount, 0m, companyId: fromAccount.CompanyId));
            journalEntry.AddLine(JournalEntryLine.Create(
                fromAccount.GlAccountId, 0m, request.Amount, fromCurrency.Value.Currency.Code, fromRate, 0m, baseAmount, companyId: fromAccount.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            outbound = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FromBankAccountId, BankTransactionType.TransferOut, request.Amount, request.TransactionDate,
                toAccount.GlAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);

            inbound = BankTransaction.Create(
                id => $"BTX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.ToBankAccountId, BankTransactionType.TransferIn, toAmount, request.TransactionDate,
                fromAccount.GlAccountId, journalEntry.Id, request.Description ?? request.ReferenceNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankTransfer.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankTransfer.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(outbound, cancellationToken);
        await unitOfWork.Repository<BankTransaction>().AddAsync(inbound, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
