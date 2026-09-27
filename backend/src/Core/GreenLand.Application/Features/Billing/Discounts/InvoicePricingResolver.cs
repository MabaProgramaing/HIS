using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts;

/// <summary>One invoice line as keyed (on create) or as stored (on post) -- ids only, resolved here.</summary>
public sealed record InvoiceLineSpec(
    Guid? ItemId,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    Guid? AccountId,
    Guid? TaxCodeId,
    Guid? TaxGroupId,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    Guid? DiscountRuleSetId);

/// <summary>The invoice-level inputs to pricing. <paramref name="CustomerId"/> is for sales,
/// <paramref name="SupplierId"/> for purchases.</summary>
public sealed record InvoiceHeaderSpec(
    DiscountDirection Direction,
    DateOnly InvoiceDate,
    Guid? CustomerId,
    Guid? SupplierId,
    Guid? ContractId,
    Guid? DiscountRuleSetId,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    decimal ExchangeRate = 1m);

public sealed record InvoicePricingInputs(IReadOnlyList<InvoiceLineDraft> Lines, InvoiceDiscountTerms Discounts);

/// <summary>
/// Loads everything the Discount Engine (<see cref="InvoicePricing"/>) needs for one invoice -- each line's
/// tax (via <see cref="InvoiceTaxResolver"/>), item category and picked discount, the header's picked
/// discount, the automatic rule sets that could apply, the customer's group and the configured calculation
/// order -- so that discount and tax are resolved together, in spec §43's order, by the domain rather
/// than side by side in each handler.
///
/// Used twice per invoice: at drafting, to price the lines, and at posting, to re-price them against the
/// configuration as it stands then (<see cref="VerifyUnchangedAsync"/>). A draft whose discounts would now
/// come out differently is refused rather than posted at a figure the rules no longer produce -- the
/// same stance <see cref="InvoiceTaxResolver.BuildTransactionsAsync"/> takes for a changed tax setup.
/// </summary>
public sealed class InvoicePricingResolver(IApplicationDbContext dbContext)
{
    public InvoiceTaxResolver Tax { get; } = new(dbContext);

    public async Task<Result<InvoicePricingInputs>> ResolveAsync(
        InvoiceHeaderSpec header, IReadOnlyList<InvoiceLineSpec> lines, CancellationToken cancellationToken)
    {
        var pickedIds = lines.Select(l => l.DiscountRuleSetId).Append(header.DiscountRuleSetId).OfType<Guid>().Distinct().ToList();

        var picked = await dbContext.DiscountRuleSets.AsNoTracking()
            .Include(s => s.Rules)
            .Where(s => pickedIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        if (picked.Count != pickedIds.Count)
            return Result.Failure<InvoicePricingInputs>(Error.Validation("InvoiceDiscount.InvalidDiscountRuleSet", "One or more chosen discounts do not exist."));

        var itemIds = lines.Select(l => l.ItemId).OfType<Guid>().Distinct().ToList();

        var categoryByItem = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.CategoryId, cancellationToken);

        var drafts = new List<InvoiceLineDraft>(lines.Count);

        foreach (var line in lines)
        {
            var tax = await Tax.ResolveAsync(line.TaxCodeId, line.TaxGroupId, header.InvoiceDate, cancellationToken);

            if (tax.IsFailure)
                return Result.Failure<InvoicePricingInputs>(tax.FirstError);

            drafts.Add(new InvoiceLineDraft(line.ItemId, line.Description, line.Quantity, line.UnitPrice)
            {
                ItemCategoryId = line.ItemId is { } itemId && categoryByItem.TryGetValue(itemId, out var categoryId) ? categoryId : null,
                AccountId = line.AccountId,
                Tax = tax.Value,
                DiscountType = line.DiscountType,
                DiscountValue = line.DiscountValue,
                DiscountRuleSet = line.DiscountRuleSetId is { } setId ? picked[setId] : null,
            });
        }

        // A deactivated group is treated as no group -- its members stop qualifying for its discounts.
        Guid? customerGroupId = header.Direction == DiscountDirection.Sales && header.CustomerId is { } customerId
            ? await dbContext.Customers.AsNoTracking()
                .Where(c => c.Id == customerId)
                .Join(dbContext.CustomerGroups.AsNoTracking().Where(g => g.IsActive), c => c.CustomerGroupId, g => g.Id, (c, g) => (Guid?)g.Id)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        // Narrowed in the database to what could possibly apply; the domain re-checks every condition.
        var automatic = await dbContext.DiscountRuleSets.AsNoTracking()
            .Include(s => s.Rules)
            .Where(s => s.IsActive
                && s.Application == DiscountApplication.Automatic
                && s.Direction == header.Direction
                && s.EffectiveFrom <= header.InvoiceDate
                && (s.EffectiveTo == null || s.EffectiveTo >= header.InvoiceDate)
                && (s.CustomerId == null || s.CustomerId == header.CustomerId)
                && (s.CustomerGroupId == null || s.CustomerGroupId == customerGroupId)
                && (s.SupplierId == null || s.SupplierId == header.SupplierId)
                && (s.ContractId == null || s.ContractId == header.ContractId))
            .ToListAsync(cancellationToken);

        var policy = await dbContext.DiscountCalculationPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Direction == header.Direction, cancellationToken);

        var terms = new InvoiceDiscountTerms
        {
            Rounding = await Tax.RoundingAsync(cancellationToken),
            Order = policy?.ToOrder() ?? DiscountCalculationOrder.Default,
            AutomaticRuleSets = automatic,
            DiscountRuleSet = header.DiscountRuleSetId is { } headerSetId ? picked[headerSetId] : null,
            DiscountType = header.DiscountType,
            DiscountValue = header.DiscountValue,
            CustomerGroupId = customerGroupId,
            ExchangeRate = header.ExchangeRate,
        };

        return Result.Success(new InvoicePricingInputs(drafts, terms));
    }

    /// <summary>Re-prices a stored draft's lines (given in line-number order) and fails unless every line
    /// comes out exactly as it was drafted.</summary>
    public async Task<Result> VerifyUnchangedAsync(
        InvoiceHeaderSpec header,
        IReadOnlyList<InvoiceLineSpec> lines,
        Func<Guid?, DiscountParty> partyFor,
        Func<int, InvoiceLinePricing, bool> isPricedAs,
        CancellationToken cancellationToken)
    {
        var inputs = await ResolveAsync(header, lines, cancellationToken);

        if (inputs.IsFailure)
            return Result.Failure(inputs.FirstError);

        IReadOnlyList<InvoiceLinePricing> repriced;

        try
        {
            repriced = InvoicePricing.Calculate(inputs.Value.Lines, partyFor(inputs.Value.Discounts.CustomerGroupId), inputs.Value.Discounts);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(ConfigurationChanged($"it can no longer be priced: {ex.Message}"));
        }

        var changed = Enumerable.Range(0, repriced.Count).Where(i => !isPricedAs(i, repriced[i])).Select(i => i + 1).ToList();

        return changed.Count == 0
            ? Result.Success()
            : Result.Failure(ConfigurationChanged($"line(s) {string.Join(", ", changed)} now price differently"));
    }

    private static Error ConfigurationChanged(string detail) => Error.Validation(
        "InvoicePricing.ConfigurationChanged",
        $"The invoice's discounts or tax changed since it was drafted -- {detail}. Cancel and recreate the invoice.");
}
