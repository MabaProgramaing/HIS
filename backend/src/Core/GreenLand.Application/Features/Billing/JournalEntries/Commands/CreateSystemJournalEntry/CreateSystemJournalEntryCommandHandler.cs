using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;

/// <summary>
/// The whole of the drafting rule, in one place, for both entry points (HIS-182).
///
/// <para>
/// This body used to live in <c>CreateJournalEntryCommandHandler</c>, which is now a four-line delegator
/// that supplies the caller's id as the drafter. Nothing about the validation changed; what changed is that
/// there is a way in that does not require a finance permission, for the postings no person initiates.
/// </para>
/// </summary>
public sealed class CreateSystemJournalEntryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateSystemJournalEntryCommand, Result<Guid>>
{
    /// <summary>
    /// Named because a caller has to be able to tell "already posted" from every other refusal (HIS-223).
    /// <c>InventoryCostToJournalHandler</c> must mark a duplicate processed, and must NOT mark a genuine
    /// rejection -- that path is deliberately re-drivable, and a duplicate taking it would come back
    /// forever.
    /// </summary>
    public const string DuplicateSourceReferenceErrorCode = "JournalEntry.DuplicateSourceReference";

    public async Task<Result<Guid>> Handle(CreateSystemJournalEntryCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.NoLines", "A journal entry must have at least one line."));

        // A source reference is an idempotency key, so this refuses to use one twice (HIS-223). The pair
        // was carried, stored and indexed for lookup, and nothing enforced it: InventoryCostToJournalHandler
        // commits its entry in one transaction and marks the inbox row in a separate save -- a seam its own
        // doc comment explains and defends -- so a crash between the two left the posting made and the
        // message unmarked, and a re-drive posted the same inventory cost to a hospital general ledger a
        // second time. The duplicate was indistinguishable by eye: the description this builds is
        // "Inventory {direction}: item {id}", identical for the same item moving the same way on the same
        // day, so it surfaced at reconciliation weeks later rather than at the time.
        //
        // Checked here rather than left to the unique index alone, for two reasons. It answers with a named
        // error the caller can act on -- "already posted, mark the message done" -- instead of a
        // DbUpdateException that would leave the refused entry tracked as Added and blow up the caller's
        // NEXT save. And it costs one indexed read on the pair that is now unique. The index remains the
        // real guarantee: this read cannot close the race between two dispatchers, and it is not trying to.
        //
        // Trimmed, because JournalEntry.Create trims what it stores, and an untrimmed comparison would miss
        // the row it is looking for.
        var sourceType = request.SourceType?.Trim();

        if (!string.IsNullOrEmpty(sourceType) && request.SourceId is { } sourceId)
        {
            // ReversalOfJournalEntryId == null mirrors the index's own second clause, so the read and the
            // constraint cannot disagree about what "already posted" means. A reversal carries the
            // original's source reference on purpose (spec §158), and counting it here would refuse a
            // legitimate posting on the grounds that its own undo exists.
            var alreadyPosted = await dbContext.JournalEntries.AsNoTracking()
                .AnyAsync(
                    e => e.SourceType == sourceType
                         && e.SourceId == sourceId
                         && e.ReversalOfJournalEntryId == null,
                    cancellationToken);

            if (alreadyPosted)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    DuplicateSourceReferenceErrorCode,
                    $"A journal entry for source '{sourceType}' {sourceId} already exists."));
            }
        }

        var fiscalPeriodExists = await dbContext.FiscalPeriods.AsNoTracking()
            .AnyAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (!fiscalPeriodExists)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var accountIds = request.Lines.Select(l => l.AccountId).Distinct().ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidAccount", "One or more specified accounts do not exist."));

        var nonPostingAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount);

        if (nonPostingAccount is not null)
            return Result.Failure<Guid>(Error.Validation(
                "JournalEntry.NotPostingAccount", $"Account '{nonPostingAccount.Code}' is a header account and cannot receive postings."));

        var inactiveAccount = accounts.FirstOrDefault(a => !a.IsActive);

        if (inactiveAccount is not null)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InactiveAccount", $"Account '{inactiveAccount.Code}' is deactivated."));

        var currencyCodes = request.Lines.Select(l => l.CurrencyCode.Trim().ToUpperInvariant()).Distinct().ToList();

        var currencies = await dbContext.Currencies.AsNoTracking()
            .Where(c => currencyCodes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, cancellationToken);

        if (currencies.Count != currencyCodes.Count)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidCurrency", "One or more specified currencies do not exist."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("JournalEntry.NoBaseCurrency", "No base currency is configured yet."));

        // For each non-base currency in use, the rate effective on/before the entry date (spec §45
        // "as-of" lookup, matching how a period-end revaluation or a back-dated entry needs the rate
        // that was actually in force then, not today's).
        var nonBaseCurrencyCodes = currencyCodes.Where(code => code != baseCurrency.Code).ToList();
        var ratesByCurrency = new Dictionary<string, decimal>();

        foreach (var currencyCode in nonBaseCurrencyCodes)
        {
            var rate = await dbContext.ExchangeRates.AsNoTracking()
                .Where(r => r.CurrencyCode == currencyCode && r.EffectiveDate <= request.EntryDate)
                .OrderByDescending(r => r.EffectiveDate)
                .Select(r => (decimal?)r.Rate)
                .FirstOrDefaultAsync(cancellationToken);

            if (rate is null)
                return Result.Failure<Guid>(Error.Validation(
                    "JournalEntry.NoExchangeRate", $"No exchange rate for '{currencyCode}' is effective on or before {request.EntryDate}."));

            ratesByCurrency[currencyCode] = rate.Value;
        }

        var costCenterIds = request.Lines.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();

        if (costCenterIds.Count > 0)
        {
            var existingCostCenterCount = await dbContext.BillingCostCenters.AsNoTracking()
                .CountAsync(c => costCenterIds.Contains(c.Id), cancellationToken);

            if (existingCostCenterCount != costCenterIds.Count)
                return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidCostCenter", "One or more specified cost centers do not exist."));
        }

        var profitCenterIds = request.Lines.Where(l => l.ProfitCenterId is not null).Select(l => l.ProfitCenterId!.Value).Distinct().ToList();

        if (profitCenterIds.Count > 0)
        {
            var existingProfitCenterCount = await dbContext.ProfitCenters.AsNoTracking()
                .CountAsync(p => profitCenterIds.Contains(p.Id), cancellationToken);

            if (existingProfitCenterCount != profitCenterIds.Count)
                return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidProfitCenter", "One or more specified profit centers do not exist."));
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.EntryDate,
            request.Description,
            request.SourceType,
            request.SourceId,
            request.CreatedByUserId);

        foreach (var line in request.Lines)
        {
            var currencyCode = line.CurrencyCode.Trim().ToUpperInvariant();
            var exchangeRate = currencyCode == baseCurrency.Code ? 1m : ratesByCurrency[currencyCode];

            // No configurable Rounding Engine exists yet (spec §94) -- rounds to the base currency's
            // own decimal places, away from zero, which is correct for the base-currency case
            // (rate=1, no rounding actually occurs) and a reasonable default for converted amounts.
            var baseDebit = Math.Round(line.DebitAmount * exchangeRate, baseCurrency.DecimalPlaces, MidpointRounding.AwayFromZero);
            var baseCredit = Math.Round(line.CreditAmount * exchangeRate, baseCurrency.DecimalPlaces, MidpointRounding.AwayFromZero);

            try
            {
                journalEntry.AddLine(JournalEntryLine.Create(
                    line.AccountId,
                    line.DebitAmount,
                    line.CreditAmount,
                    currencyCode,
                    exchangeRate,
                    baseCurrencyDebitAmount: baseDebit,
                    baseCurrencyCreditAmount: baseCredit,
                    line.Description,
                    line.CostCenterId,
                    line.ProfitCenterId));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidLine", ex.Message));
            }
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
