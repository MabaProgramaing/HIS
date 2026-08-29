using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;

public sealed class RecordTaxTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordTaxTransactionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordTaxTransactionCommand request, CancellationToken cancellationToken)
    {
        var taxCode = await dbContext.TaxCodes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TaxCodeId, cancellationToken);

        if (taxCode is null || !taxCode.IsActive)
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.InvalidTaxCode", $"Tax code must exist and be active (was {(taxCode is null ? "not found" : taxCode.Code)})."));

        if (!taxCode.IsEffectiveOn(request.TransactionDate))
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.TaxCodeNotEffective", $"Tax code '{taxCode.Code}' is not effective on {request.TransactionDate}."));

        var accountIds = new[] { request.TaxAccountId, request.OffsetAccountId };
        var accounts = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var accountId in accountIds.Distinct())
        {
            if (!accounts.TryGetValue(accountId, out var account) || !account.IsPostingAccount || !account.IsActive)
                return Result.Failure<Guid>(Error.Validation(
                    "TaxTransaction.InvalidAccount", $"Every account must be an active posting account (problem: {(accounts.TryGetValue(accountId, out var found) ? found.Code : accountId.ToString())})."));
        }

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "TaxTransaction.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var taxAmount = Math.Round(request.TaxableAmount * taxCode.Rate / 100m, 4);

        if (taxAmount <= 0)
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.ZeroTax", $"Tax code '{taxCode.Code}' computes to zero tax on this amount -- nothing to record."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"{request.Direction} tax ({taxCode.Code}) on {request.TaxableAmount}",
            sourceType: "TaxTransaction",
            sourceId: null);

        TaxTransaction transaction;

        try
        {
            if (request.Direction == TaxDirection.Output)
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, taxAmount, 0m, baseCurrency.Code, 1m, taxAmount, 0m));
                journalEntry.AddLine(JournalEntryLine.Create(request.TaxAccountId, 0m, taxAmount, baseCurrency.Code, 1m, 0m, taxAmount));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.TaxAccountId, taxAmount, 0m, baseCurrency.Code, 1m, taxAmount, 0m));
                journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, 0m, taxAmount, baseCurrency.Code, 1m, 0m, taxAmount));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            transaction = TaxTransaction.Create(
                request.TaxCodeId, request.Direction, request.TransactionDate, request.TaxableAmount, taxCode.Rate,
                request.FiscalPeriodId, journalEntry.Id, request.Description);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("TaxTransaction.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<TaxTransaction>().AddAsync(transaction, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
