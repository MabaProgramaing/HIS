using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax;

/// <summary>A posted invoice line as far as tax is concerned -- the same shape for both invoice types.
/// <paramref name="TaxableAmount"/> is what the Discount Engine decided tax is charged on (spec §43): the
/// net after discounts, or the gross when the calculation order taxes before discount.</summary>
public sealed record TaxedInvoiceLine(int LineNumber, Guid? TaxCodeId, Guid? TaxGroupId, decimal TaxableAmount, decimal TaxAmount);

/// <summary>
/// Connects Sales/Purchase Invoice lines to the Tax Engine (spec §39): resolves a line's tax code or
/// tax group to the rates it applies on the invoice date (so the Discount Engine can tax the line once
/// its discounts are settled -- see <c>InvoicePricingResolver</c>, which drives this), and at posting
/// turns every taxed line into the <see cref="TaxTransaction"/>s the tax summary and reconciliation read. Holds one instance per request so a code or group shared by many lines is
/// loaded once.
/// </summary>
public sealed class InvoiceTaxResolver(IApplicationDbContext dbContext)
{
    private readonly Dictionary<(Guid? TaxCodeId, Guid? TaxGroupId, DateOnly AsOf), Result<InvoiceLineTax?>> _resolved = [];

    private RoundingRules? _rounding;

    /// <summary>The configured rounding rules (spec §94), loaded once per request.</summary>
    public async Task<RoundingRules> RoundingAsync(CancellationToken cancellationToken) =>
        _rounding ??= await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);

    public async Task<Result<InvoiceLineTax?>> ResolveAsync(Guid? taxCodeId, Guid? taxGroupId, DateOnly asOf, CancellationToken cancellationToken)
    {
        if (taxCodeId is null && taxGroupId is null)
            return Result.Success<InvoiceLineTax?>(null);

        if (taxCodeId is not null && taxGroupId is not null)
            return Result.Failure<InvoiceLineTax?>(Error.Validation("InvoiceTax.Ambiguous", "A line takes either a tax code or a tax group, not both."));

        var key = (taxCodeId, taxGroupId, asOf);

        if (!_resolved.TryGetValue(key, out var result))
        {
            result = taxCodeId is { } codeId
                ? await ResolveCodeAsync(codeId, asOf, cancellationToken)
                : await ResolveGroupAsync(taxGroupId!.Value, asOf, cancellationToken);

            _resolved[key] = result;
        }

        return result;
    }

    /// <summary>
    /// One <see cref="TaxTransaction"/> per tax code per taxed line, all pointing at the invoice's own
    /// Journal Entry. The tax is recomputed from the current configuration and must still equal what the
    /// line recorded when it was drafted -- a tax group can gain a member or a code be deactivated in the
    /// meantime, and posting a figure the tax records can't reproduce would put the ledger and the tax
    /// reports out of step. Tax is reported in the base currency: for a foreign-currency invoice
    /// (<paramref name="toBaseCurrency"/> given) each component's taxable amount is converted at the invoice's rate
    /// and the tax recomputed on that, the way a tax return values a foreign-currency supply.
    /// </summary>
    public async Task<Result<IReadOnlyList<TaxTransaction>>> BuildTransactionsAsync(
        IEnumerable<TaxedInvoiceLine> lines,
        TaxDirection direction,
        DateOnly transactionDate,
        Guid fiscalPeriodId,
        Guid journalEntryId,
        Guid? taxAccountId,
        string documentNumber,
        CancellationToken cancellationToken,
        Func<decimal, decimal>? toBaseCurrency = null)
    {
        var transactions = new List<TaxTransaction>();
        var rounding = await RoundingAsync(cancellationToken);

        foreach (var line in lines.Where(l => l.TaxCodeId is not null || l.TaxGroupId is not null))
        {
            var resolved = await ResolveAsync(line.TaxCodeId, line.TaxGroupId, transactionDate, cancellationToken);

            if (resolved.IsFailure)
                return Result.Failure<IReadOnlyList<TaxTransaction>>(resolved.FirstError);

            var components = resolved.Value!.Apply(line.TaxableAmount, rounding.Tax);

            if (components.Sum(c => c.TaxAmount) != line.TaxAmount)
            {
                return Result.Failure<IReadOnlyList<TaxTransaction>>(Error.Validation(
                    "InvoiceTax.ConfigurationChanged",
                    $"Line {line.LineNumber}'s tax no longer computes to the {line.TaxAmount} it was drafted with -- the tax setup changed since. Cancel and recreate the invoice."));
            }

            if (taxAccountId is null)
                return Result.Failure<IReadOnlyList<TaxTransaction>>(Error.Validation("InvoiceTax.NoTaxAccount", "The invoice has taxed lines but no tax account."));

            // A zero-rated component is recorded with its taxable amount so zero-rated supplies are reportable; a
            // positive rate that rounds to nothing on a tiny amount has no tax event to record.
            foreach (var component in components.Where(c => c.TaxAmount > 0 || (c.Rate == 0 && c.TaxableAmount > 0)))
            {
                var taxable = toBaseCurrency?.Invoke(component.TaxableAmount) ?? component.TaxableAmount;

                if (taxable <= 0)
                    continue;

                var description = $"{documentNumber} line {line.LineNumber}";
                var transaction = component.Rate == 0
                    ? TaxTransaction.CreateZeroRated(
                        component.TaxCodeId, direction, transactionDate, taxable, fiscalPeriodId, journalEntryId, taxAccountId.Value, description)
                    : TaxTransaction.Create(
                        component.TaxCodeId, direction, transactionDate, taxable, component.Rate,
                        fiscalPeriodId, journalEntryId, taxAccountId.Value, description, rounding.Tax);

                transaction.AttributeToLine(line.LineNumber);
                transactions.Add(transaction);
            }
        }

        return Result.Success<IReadOnlyList<TaxTransaction>>(transactions);
    }

    private async Task<Result<InvoiceLineTax?>> ResolveCodeAsync(Guid taxCodeId, DateOnly asOf, CancellationToken cancellationToken)
    {
        var taxCode = await dbContext.TaxCodes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taxCodeId, cancellationToken);

        if (CheckUsable(taxCode, asOf) is { } error)
            return Result.Failure<InvoiceLineTax?>(error);

        return Result.Success<InvoiceLineTax?>(InvoiceLineTax.ForCode(taxCode!.Id, taxCode.Rate));
    }

    private async Task<Result<InvoiceLineTax?>> ResolveGroupAsync(Guid taxGroupId, DateOnly asOf, CancellationToken cancellationToken)
    {
        var group = await dbContext.TaxGroups.AsNoTracking().Include(g => g.Members).FirstOrDefaultAsync(g => g.Id == taxGroupId, cancellationToken);

        if (group is null || !group.IsActive)
        {
            return Result.Failure<InvoiceLineTax?>(Error.Validation(
                "InvoiceTax.InvalidTaxGroup", $"Tax group must exist and be active (was {(group is null ? "not found" : group.Code)})."));
        }

        if (group.Members.Count == 0)
            return Result.Failure<InvoiceLineTax?>(Error.Validation("InvoiceTax.EmptyTaxGroup", $"Tax group '{group.Code}' has no members yet."));

        var memberCodeIds = group.Members.Select(m => m.TaxCodeId).ToList();
        var codes = await dbContext.TaxCodes.AsNoTracking().Where(t => memberCodeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);

        var components = new List<TaxRateComponent>();

        foreach (var member in group.Members.OrderBy(m => m.SortOrder))
        {
            var taxCode = codes.GetValueOrDefault(member.TaxCodeId);

            if (CheckUsable(taxCode, asOf) is { } error)
                return Result.Failure<InvoiceLineTax?>(error);

            components.Add(new TaxRateComponent(taxCode!.Id, taxCode.Rate, member.IsCompound));
        }

        return Result.Success<InvoiceLineTax?>(InvoiceLineTax.ForGroup(group.Id, components));
    }

    private static Error? CheckUsable(TaxCode? taxCode, DateOnly asOf)
    {
        if (taxCode is null || !taxCode.IsActive)
        {
            return Error.Validation(
                "InvoiceTax.InvalidTaxCode", $"Tax code must exist and be active (was {(taxCode is null ? "not found" : taxCode.Code)}).");
        }

        if (!taxCode.IsEffectiveOn(asOf))
            return Error.Validation("InvoiceTax.TaxCodeNotEffective", $"Tax code '{taxCode.Code}' is not effective on {asOf}.");

        return null;
    }
}
