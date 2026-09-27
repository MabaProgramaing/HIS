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
/// A tax group posts one entry per leg so each member's tax is independently traceable to its own
/// two-line entry, the same shape a single-code transaction has.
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
        string? Description,
        Guid? CompanyId = null);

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

        var taxRounding = (await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken)).Tax;
        var taxAmount = taxRounding.Round(request.TaxableAmount * taxCode.Rate / 100m);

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
                journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, taxAmount, 0m, baseCurrency.Code, 1m, taxAmount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(request.TaxAccountId, 0m, taxAmount, baseCurrency.Code, 1m, 0m, taxAmount, companyId: request.CompanyId));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(request.TaxAccountId, taxAmount, 0m, baseCurrency.Code, 1m, taxAmount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(request.OffsetAccountId, 0m, taxAmount, baseCurrency.Code, 1m, 0m, taxAmount, companyId: request.CompanyId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            var transaction = TaxTransaction.Create(
                request.TaxCodeId, request.Direction, request.TransactionDate, request.TaxableAmount, taxCode.Rate,
                request.FiscalPeriodId, journalEntry.Id, request.TaxAccountId, request.Description, taxRounding);
            transaction.AssignCompany(request.CompanyId);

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
