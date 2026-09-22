using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax;

/// <summary>
/// Builds one tax leg -- a single <see cref="TaxCode"/> applied to one taxable amount, its own
/// two-line Journal Entry, and the <see cref="TaxTransaction"/> that records it -- shared by
/// <c>RecordTaxTransactionCommandHandler</c> (one leg) and <c>RecordTaxGroupTransactionCommandHandler</c>
/// (several legs, one per <see cref="TaxGroup"/> member). Neither the built <see cref="JournalEntry"/>
/// nor the <see cref="TaxTransaction"/> is added to the unit of work here -- the caller does that,
/// so a group's several legs commit in exactly one transaction, all or nothing, the same as if they
/// had been entered one at a time and just happened to share a save.
///
/// A tax group is deliberately not one combined multi-account Journal Entry: <c>GetTaxReconciliationQueryHandler</c>
/// already assumes every <see cref="TaxTransaction"/>'s own Journal Entry has exactly two lines (one
/// Dr, one Cr) to find "the" tax account for it -- a shared entry with one leg per tax code would
/// break that assumption for every code but the first. One entry per leg keeps every existing reader
/// of <see cref="TaxTransaction"/> correct without any of them needing to change.
/// </summary>
internal static class TaxLegRecorder
{
    public sealed record Request(
        Guid TaxCodeId,
        TaxDirection Direction,
        DateOnly TransactionDate,
        decimal TaxableAmount,
        Guid FiscalPeriodId,
        Guid TaxAccountId,
        Guid OffsetAccountId,
        string? Description);

    public static async Task<Result<(JournalEntry Entry, TaxTransaction Transaction)>> BuildAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, Request request, CancellationToken cancellationToken)
    {
        var taxCode = await dbContext.TaxCodes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TaxCodeId, cancellationToken);

        if (taxCode is null || !taxCode.IsActive)
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation(
                "TaxTransaction.InvalidTaxCode", $"Tax code must exist and be active (was {(taxCode is null ? "not found" : taxCode.Code)})."));
        }

        if (!taxCode.IsEffectiveOn(request.TransactionDate))
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation(
                "TaxTransaction.TaxCodeNotEffective", $"Tax code '{taxCode.Code}' is not effective on {request.TransactionDate}."));
        }

        var accountIds = new[] { request.TaxAccountId, request.OffsetAccountId };
        var accounts = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var accountId in accountIds.Distinct())
        {
            if (!accounts.TryGetValue(accountId, out var account) || !account.IsPostingAccount || !account.IsActive)
            {
                return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation(
                    "TaxTransaction.InvalidAccount",
                    $"Every account must be an active posting account (problem: {(accounts.TryGetValue(accountId, out var found) ? found.Code : accountId.ToString())})."));
            }
        }

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation("TaxTransaction.NoBaseCurrency", "No base currency is configured yet."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation(
                "TaxTransaction.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));
        }

        var taxAmount = Math.Round(request.TaxableAmount * taxCode.Rate / 100m, 4);

        if (taxAmount <= 0)
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation(
                "TaxTransaction.ZeroTax", $"Tax code '{taxCode.Code}' computes to zero tax on this amount -- nothing to record."));
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.TransactionDate,
            request.Description ?? $"{request.Direction} tax ({taxCode.Code}) on {request.TaxableAmount}",
            sourceType: "TaxTransaction",
            sourceId: null);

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

            var transaction = TaxTransaction.Create(
                request.TaxCodeId, request.Direction, request.TransactionDate, request.TaxableAmount, taxCode.Rate,
                request.FiscalPeriodId, journalEntry.Id, request.Description);

            return Result.Success((journalEntry, transaction));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation("TaxTransaction.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<(JournalEntry, TaxTransaction)>(Error.Validation("TaxTransaction.Invalid", ex.Message));
        }
    }
}
