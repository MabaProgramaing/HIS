using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

/// <summary>
/// Validates a set of lines against the chart of accounts, currencies and dimensions, converts each to
/// the base currency, and returns a balanced-shape Draft <see cref="JournalEntry"/> that has not been
/// persisted. Shared by the user-facing <see cref="CreateJournalEntryCommand"/> and by system-initiated
/// postings, so a journal entry is built by exactly one set of rules whoever asks for it.
/// </summary>
internal static class JournalEntryBuilder
{
    public static async Task<Result<JournalEntry>> BuildAsync(
        IApplicationDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        Guid fiscalPeriodId,
        DateOnly entryDate,
        string? description,
        IReadOnlyList<CreateJournalEntryLineInput> lines,
        string? sourceType,
        Guid? sourceId,
        CancellationToken cancellationToken,
        Guid? createdByUserId = null)
    {
        if (lines.Count == 0)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.NoLines", "A journal entry must have at least one line."));

        var fiscalPeriodExists = await dbContext.FiscalPeriods.AsNoTracking()
            .AnyAsync(p => p.Id == fiscalPeriodId, cancellationToken);

        if (!fiscalPeriodExists)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidAccount", "One or more specified accounts do not exist."));

        var nonPostingAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount);

        if (nonPostingAccount is not null)
            return Result.Failure<JournalEntry>(Error.Validation(
                "JournalEntry.NotPostingAccount", $"Account '{nonPostingAccount.Code}' is a header account and cannot receive postings."));

        var inactiveAccount = accounts.FirstOrDefault(a => !a.IsActive);

        if (inactiveAccount is not null)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InactiveAccount", $"Account '{inactiveAccount.Code}' is deactivated."));

        var currencyCodes = lines.Select(l => l.CurrencyCode.Trim().ToUpperInvariant()).Distinct().ToList();

        var currencies = await dbContext.Currencies.AsNoTracking()
            .Where(c => currencyCodes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, cancellationToken);

        if (currencies.Count != currencyCodes.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCurrency", "One or more specified currencies do not exist."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.NoBaseCurrency", "No base currency is configured yet."));

        // For each non-base currency in use, the rate effective on/before the entry date (spec §45
        // "as-of" lookup, matching how a period-end revaluation or a back-dated entry needs the rate
        // that was actually in force then, not today's).
        var nonBaseCurrencyCodes = currencyCodes.Where(code => code != baseCurrency.Code).ToList();
        var ratesByCurrency = new Dictionary<string, decimal>();

        foreach (var currencyCode in nonBaseCurrencyCodes)
        {
            var rate = await dbContext.ExchangeRates.AsNoTracking()
                .Where(r => r.CurrencyCode == currencyCode && r.EffectiveDate <= entryDate && r.RateType == ExchangeRateType.Average)
                .OrderByDescending(r => r.EffectiveDate)
                .Select(r => (decimal?)r.Rate)
                .FirstOrDefaultAsync(cancellationToken);

            if (rate is null)
                return Result.Failure<JournalEntry>(Error.Validation(
                    "JournalEntry.NoExchangeRate", $"No exchange rate for '{currencyCode}' is effective on or before {entryDate}."));

            ratesByCurrency[currencyCode] = rate.Value;
        }

        var costCenterIds = lines.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();

        if (costCenterIds.Count > 0)
        {
            var existingCostCenterCount = await dbContext.BillingCostCenters.AsNoTracking()
                .CountAsync(c => costCenterIds.Contains(c.Id), cancellationToken);

            if (existingCostCenterCount != costCenterIds.Count)
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCostCenter", "One or more specified cost centers do not exist."));
        }

        var profitCenterIds = lines.Where(l => l.ProfitCenterId is not null).Select(l => l.ProfitCenterId!.Value).Distinct().ToList();

        if (profitCenterIds.Count > 0)
        {
            var existingProfitCenterCount = await dbContext.ProfitCenters.AsNoTracking()
                .CountAsync(p => profitCenterIds.Contains(p.Id), cancellationToken);

            if (existingProfitCenterCount != profitCenterIds.Count)
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidProfitCenter", "One or more specified profit centers do not exist."));
        }

        // The other ten spec §7 dimensions (Company/Branch/Department/Project/BusinessUnit/Employee/
        // SalesChannel/Region/Contract/CustomDimension) -- same existence-only check as Cost/Profit
        // Center above, just table after table rather than one shared helper, since each is its own
        // reference table with its own DbSet (see IApplicationDbContext's own note on why).
        var companyIds = lines.Where(l => l.CompanyId is not null).Select(l => l.CompanyId!.Value).Distinct().ToList();

        if (companyIds.Count > 0 && await dbContext.Companies.AsNoTracking().CountAsync(x => companyIds.Contains(x.Id), cancellationToken) != companyIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCompany", "One or more specified companies do not exist."));

        var branchIds = lines.Where(l => l.BranchId is not null).Select(l => l.BranchId!.Value).Distinct().ToList();

        if (branchIds.Count > 0 && await dbContext.Branches.AsNoTracking().CountAsync(x => branchIds.Contains(x.Id), cancellationToken) != branchIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidBranch", "One or more specified branches do not exist."));

        var departmentIds = lines.Where(l => l.DepartmentId is not null).Select(l => l.DepartmentId!.Value).Distinct().ToList();

        if (departmentIds.Count > 0 && await dbContext.Departments.AsNoTracking().CountAsync(x => departmentIds.Contains(x.Id), cancellationToken) != departmentIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidDepartment", "One or more specified departments do not exist."));

        var projectIds = lines.Where(l => l.ProjectId is not null).Select(l => l.ProjectId!.Value).Distinct().ToList();

        if (projectIds.Count > 0 && await dbContext.Projects.AsNoTracking().CountAsync(x => projectIds.Contains(x.Id), cancellationToken) != projectIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidProject", "One or more specified projects do not exist."));

        var businessUnitIds = lines.Where(l => l.BusinessUnitId is not null).Select(l => l.BusinessUnitId!.Value).Distinct().ToList();

        if (businessUnitIds.Count > 0 && await dbContext.BusinessUnits.AsNoTracking().CountAsync(x => businessUnitIds.Contains(x.Id), cancellationToken) != businessUnitIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidBusinessUnit", "One or more specified business units do not exist."));

        var employeeIds = lines.Where(l => l.EmployeeId is not null).Select(l => l.EmployeeId!.Value).Distinct().ToList();

        if (employeeIds.Count > 0 && await dbContext.BillingEmployees.AsNoTracking().CountAsync(x => employeeIds.Contains(x.Id), cancellationToken) != employeeIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidEmployee", "One or more specified employees do not exist."));

        var salesChannelIds = lines.Where(l => l.SalesChannelId is not null).Select(l => l.SalesChannelId!.Value).Distinct().ToList();

        if (salesChannelIds.Count > 0 && await dbContext.SalesChannels.AsNoTracking().CountAsync(x => salesChannelIds.Contains(x.Id), cancellationToken) != salesChannelIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidSalesChannel", "One or more specified sales channels do not exist."));

        var regionIds = lines.Where(l => l.RegionId is not null).Select(l => l.RegionId!.Value).Distinct().ToList();

        if (regionIds.Count > 0 && await dbContext.Regions.AsNoTracking().CountAsync(x => regionIds.Contains(x.Id), cancellationToken) != regionIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidRegion", "One or more specified regions do not exist."));

        var contractIds = lines.Where(l => l.ContractId is not null).Select(l => l.ContractId!.Value).Distinct().ToList();

        if (contractIds.Count > 0 && await dbContext.Contracts.AsNoTracking().CountAsync(x => contractIds.Contains(x.Id), cancellationToken) != contractIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidContract", "One or more specified contracts do not exist."));

        var customDimensionIds = lines.Where(l => l.CustomDimensionId is not null).Select(l => l.CustomDimensionId!.Value).Distinct().ToList();

        if (customDimensionIds.Count > 0 && await dbContext.CustomDimensions.AsNoTracking().CountAsync(x => customDimensionIds.Contains(x.Id), cancellationToken) != customDimensionIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCustomDimension", "One or more specified custom dimension values do not exist."));

        // A trading partner is another company of the group (spec §49); the line's own company is checked by the line itself.
        var partnerIds = lines.Where(l => l.IntercompanyPartnerId is not null).Select(l => l.IntercompanyPartnerId!.Value).Distinct().ToList();

        if (partnerIds.Count > 0 && await dbContext.Companies.AsNoTracking().CountAsync(x => partnerIds.Contains(x.Id), cancellationToken) != partnerIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidIntercompanyPartner", "One or more specified intercompany partners are not companies."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            fiscalPeriodId,
            entryDate,
            description,
            sourceType,
            sourceId,
            createdByUserId);

        var rounding = await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);

        foreach (var line in lines)
        {
            var currencyCode = line.CurrencyCode.Trim().ToUpperInvariant();
            var exchangeRate = currencyCode == baseCurrency.Code ? 1m : ratesByCurrency[currencyCode];

            // Converted to the base currency's own precision by the configured currency rounding (spec §94).
            var baseDebit = rounding.ToCurrency(line.DebitAmount * exchangeRate, baseCurrency.DecimalPlaces);
            var baseCredit = rounding.ToCurrency(line.CreditAmount * exchangeRate, baseCurrency.DecimalPlaces);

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
                    line.ProfitCenterId,
                    line.CompanyId,
                    line.BranchId,
                    line.DepartmentId,
                    line.ProjectId,
                    line.BusinessUnitId,
                    line.EmployeeId,
                    line.SalesChannelId,
                    line.RegionId,
                    line.ContractId,
                    line.CustomDimensionId,
                    line.IntercompanyPartnerId));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidLine", ex.Message));
            }
        }

        return Result.Success(journalEntry);
    }

    /// <summary>
    /// Refuses a source reference that is already on an entry (HIS-223). A source reference is an
    /// idempotency key for the system postings that carry one, so a re-drive of an event whose entry
    /// committed must come back as a named conflict the caller can act on ("already posted, mark the
    /// message done") rather than a second posting or a DbUpdateException from the unique index. The
    /// index stays the real guarantee; this read does not try to close the race between two dispatchers.
    /// <c>ReversalOfJournalEntryId == null</c> mirrors the index's own filter: a reversal carries the
    /// original's reference on purpose (spec §158). Trimmed because <see cref="JournalEntry.Create"/> trims.
    /// </summary>
    public static async Task<Result> EnsureSourceUnusedAsync(
        IApplicationDbContext dbContext, string? sourceType, Guid? sourceId, CancellationToken cancellationToken)
    {
        var trimmed = sourceType?.Trim();

        if (string.IsNullOrEmpty(trimmed) || sourceId is not { } id)
            return Result.Success();

        var alreadyPosted = await dbContext.JournalEntries.AsNoTracking()
            .AnyAsync(e => e.SourceType == trimmed && e.SourceId == id && e.ReversalOfJournalEntryId == null, cancellationToken);

        return alreadyPosted
            ? Result.Failure(Error.Conflict(
                DuplicateSourceReferenceErrorCode, $"A journal entry for source '{trimmed}' {id} already exists."))
            : Result.Success();
    }

    /// <summary>Named so a caller can tell "already posted" from every other refusal (HIS-223).</summary>
    public const string DuplicateSourceReferenceErrorCode = "JournalEntry.DuplicateSourceReference";
}
