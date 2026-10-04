namespace GreenLand.Domain.Entities.Billing;

/// <summary>Who and when an invoice is for, as far as discounts are concerned.</summary>
public sealed record DiscountParty(
    DiscountDirection Direction,
    DateOnly Date,
    Guid? CustomerId = null,
    Guid? CustomerGroupId = null,
    Guid? SupplierId = null,
    Guid? ContractId = null);

/// <summary>The order the three <see cref="DiscountStage"/>s run in and the tax base (spec §43) -- the
/// value <see cref="DiscountCalculationPolicy"/> stores.</summary>
public sealed record DiscountCalculationOrder
{
    public static readonly DiscountCalculationOrder Default =
        new([DiscountStage.Line, DiscountStage.Item, DiscountStage.Invoice], DiscountTaxBase.AfterDiscount);

    public IReadOnlyList<DiscountStage> Stages { get; }

    public DiscountTaxBase TaxBase { get; }

    public DiscountCalculationOrder(IReadOnlyList<DiscountStage> stages, DiscountTaxBase taxBase)
    {
        var all = Enum.GetValues<DiscountStage>();

        if (stages.Count != all.Length || stages.Distinct().Count() != all.Length || !stages.All(Enum.IsDefined))
            throw new ArgumentException("The calculation order must list the Line, Item and Invoice stages exactly once each.", nameof(stages));

        if (!Enum.IsDefined(taxBase))
            throw new ArgumentException("Tax base must be a recognized value.", nameof(taxBase));

        Stages = stages;
        TaxBase = taxBase;
    }
}

/// <summary>One line as keyed, before pricing. <see cref="DiscountType"/>/<see cref="DiscountValue"/> is a
/// manual line discount; <see cref="DiscountRuleSet"/> is a discount picked for this line instead -- one
/// or the other, never both. <see cref="ItemCategoryId"/> is looked up from the item, only for matching.</summary>
public sealed record InvoiceLineDraft(Guid? ItemId, string? Description, decimal Quantity, decimal UnitPrice)
{
    public Guid? ItemCategoryId { get; init; }

    /// <summary>The revenue (sales) or expense (purchases) account; null uses the invoice's own.</summary>
    public Guid? AccountId { get; init; }

    public InvoiceLineTax? Tax { get; init; }

    public InvoiceDiscountType? DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    public DiscountRuleSet? DiscountRuleSet { get; init; }

    /// <summary>The earlier document's line this one is carried over from (a Sales Order line, for an
    /// invoice raised from an order or its delivery) -- not used in pricing, only to keep the trail.</summary>
    public Guid? SourceLineId { get; init; }
}

/// <summary>Everything about discounts an invoice is priced under apart from its lines: the calculation
/// order, the automatic rule sets that might apply, and the header's own discount -- a manual one or a
/// picked <see cref="DiscountRuleSet"/>, never both.</summary>
public sealed record InvoiceDiscountTerms
{
    public static readonly InvoiceDiscountTerms None = new();

    public DiscountCalculationOrder Order { get; init; } = DiscountCalculationOrder.Default;

    /// <summary>Candidates only -- each is still checked against the invoice's party and date, so passing
    /// one that does not apply is harmless.</summary>
    public IReadOnlyList<DiscountRuleSet> AutomaticRuleSets { get; init; } = [];

    public DiscountRuleSet? DiscountRuleSet { get; init; }

    public InvoiceDiscountType? DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    /// <summary>The customer's group, for customer-group discounts. Sales only.</summary>
    public Guid? CustomerGroupId { get; init; }

    /// <summary>How each figure is rounded (spec §94).</summary>
    public RoundingRules Rounding { get; init; } = RoundingRules.Default;

    /// <summary>The document's rate to the base currency, for rule amounts configured in base currency (fixed discounts,
    /// minimum invoice amounts). 1 for a base-currency document.</summary>
    public decimal ExchangeRate { get; init; } = 1m;
}

/// <summary>A priced line. Each stage's discount is kept apart with the rule that gave it (null for a
/// manual discount or none), so an invoice shows exactly where every reduction came from.</summary>
public sealed record InvoiceLinePricing(
    decimal Gross,
    decimal LineDiscount,
    Guid? LineDiscountRuleId,
    decimal ItemDiscount,
    Guid? ItemDiscountRuleId,
    decimal InvoiceDiscount,
    Guid? InvoiceDiscountRuleId,
    decimal Taxable,
    decimal Net,
    decimal Tax)
{
    public decimal TotalDiscount => LineDiscount + ItemDiscount + InvoiceDiscount;
}

/// <summary>
/// The Discount Engine (spec §42-43): prices a whole invoice's lines in one pass, because an invoice-level
/// discount is shared across lines and can come before or after the line-level ones depending on the
/// configured order. Pure -- every rule set it may use is handed in -- so the application layer loads and
/// the domain decides.
///
/// <para>Gross = quantity x unit price. Then each <see cref="DiscountStage"/> in the configured order takes
/// at most one discount per line, computed on what the earlier stages left. The Invoice stage computes one
/// discount on the sum of the lines and shares it out in proportion to each line's remaining amount. The
/// result is Net; tax is charged on Net, or on Gross when the tax base is
/// <see cref="DiscountTaxBase.BeforeDiscount"/>.</para>
///
/// <para>Precedence when several discounts could apply at the same stage -- the first difference decides:
/// (1) what was chosen beats what was automatic: a line's own manual discount or picked set, then the
/// header's, then automatic sets; (2) the more specific rule, item over category over contract over
/// customer or supplier over customer group; (3) the higher breakpoint reached; (4) the larger discount;
/// (5) set code, then rule order, so the outcome never depends on load order. A rule's fixed amount that
/// would consume everything left of the line or invoice does not qualify; a manual one is an error.</para>
/// </summary>
public static class InvoicePricing
{
    private const int LineChoice = 2;
    private const int HeaderChoice = 1;
    private const int Automatic = 0;

    private sealed record Candidate(int Tier, int Specificity, decimal Breakpoint, decimal Amount, string SetCode, int SortOrder, Guid? RuleId);

    public static IReadOnlyList<InvoiceLinePricing> Calculate(
        IReadOnlyList<InvoiceLineDraft> lines, DiscountParty party, InvoiceDiscountTerms terms)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(terms);

        if (lines.Count == 0)
            throw new ArgumentException("An invoice needs at least one line.", nameof(lines));

        ValidateManual(terms.DiscountType, terms.DiscountValue, terms.DiscountRuleSet, "The invoice");
        ValidatePicked(terms.DiscountRuleSet, party, "the invoice");

        var automatic = terms.AutomaticRuleSets
            .Where(s => s.Application == DiscountApplication.Automatic && s.AppliesTo(party))
            .ToList();

        var gross = new decimal[lines.Count];
        var remaining = new decimal[lines.Count];

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            if (line.Quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(lines), "Quantity must be greater than zero.");

            if (line.UnitPrice <= 0)
                throw new ArgumentOutOfRangeException(nameof(lines), "Unit price must be greater than zero.");

            ValidateManual(line.DiscountType, line.DiscountValue, line.DiscountRuleSet, $"Line {i + 1}");
            ValidatePicked(line.DiscountRuleSet, party, $"line {i + 1}");

            gross[i] = terms.Rounding.Price.Round(line.Quantity * line.UnitPrice);
            remaining[i] = gross[i];
        }

        var discounts = new Dictionary<DiscountStage, (decimal Amount, Guid? RuleId)[]>();
        var headerSetMatched = false;
        var linePickApplied = new bool[lines.Count];

        foreach (var stage in terms.Order.Stages)
        {
            var applied = new (decimal Amount, Guid? RuleId)[lines.Count];

            if (stage == DiscountStage.Invoice)
            {
                var invoiceAmount = remaining.Sum();
                var winner = PickInvoiceDiscount(invoiceAmount, terms, automatic, ref headerSetMatched);

                if (winner is not null)
                {
                    var shares = Allocate(winner.Amount, remaining, terms.Rounding.Invoice);

                    for (var i = 0; i < lines.Count; i++)
                    {
                        applied[i] = (shares[i], winner.RuleId);
                        remaining[i] -= shares[i];
                    }
                }
            }
            else
            {
                for (var i = 0; i < lines.Count; i++)
                {
                    var winner = PickLineDiscount(stage, lines[i], i, remaining[i], terms, automatic, ref headerSetMatched);

                    if (winner is null)
                        continue;

                    applied[i] = (winner.Amount, winner.RuleId);
                    remaining[i] -= winner.Amount;
                    linePickApplied[i] |= winner.Tier == LineChoice && winner.RuleId is not null;
                }
            }

            discounts[stage] = applied;
        }

        // A discount someone deliberately picked must visibly do something -- quietly pricing the line as if
        // nothing had been chosen would leave the customer quoted a discount they never got.
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].DiscountRuleSet is { } picked && !linePickApplied[i])
                throw new ArgumentException($"Discount '{picked.Code}' has no rule that applies to line {i + 1}'s item, quantity and amount.", nameof(lines));
        }

        if (terms.DiscountRuleSet is { } headerSet && !headerSetMatched)
            throw new ArgumentException($"Discount '{headerSet.Code}' has no rule that applies to this invoice.", nameof(terms));

        var priced = new InvoiceLinePricing[lines.Count];

        for (var i = 0; i < lines.Count; i++)
        {
            // A fully discounted line would post nothing to revenue/expense yet still be a line -- and a
            // zero taxable base cannot be recorded as a tax transaction -- so it is rejected up front.
            if (remaining[i] <= 0)
                throw new ArgumentOutOfRangeException(nameof(lines), $"Line {i + 1}'s discounts ({gross[i] - remaining[i]}) must be less than the line amount ({gross[i]}).");

            var taxable = terms.Order.TaxBase == DiscountTaxBase.BeforeDiscount ? gross[i] : remaining[i];
            var tax = lines[i].Tax?.Apply(taxable, terms.Rounding.Tax).Sum(c => c.TaxAmount) ?? 0m;
            var (line, item, invoice) = (discounts[DiscountStage.Line][i], discounts[DiscountStage.Item][i], discounts[DiscountStage.Invoice][i]);

            priced[i] = new InvoiceLinePricing(
                gross[i], line.Amount, line.RuleId, item.Amount, item.RuleId, invoice.Amount, invoice.RuleId, taxable, remaining[i], tax);
        }

        return priced;
    }

    private static Candidate? PickLineDiscount(
        DiscountStage stage, InvoiceLineDraft line, int index, decimal amount, InvoiceDiscountTerms terms,
        IReadOnlyList<DiscountRuleSet> automatic, ref bool headerSetMatched)
    {
        var candidates = new List<Candidate>();

        if (stage == DiscountStage.Line && line.DiscountType is { } manualType)
        {
            var manual = ManualAmount(manualType, line.DiscountValue, amount, terms.Rounding.Line);

            if (manual >= amount)
                throw new ArgumentOutOfRangeException(nameof(line), $"Line {index + 1}'s discount ({manual}) must be less than the line amount ({amount}).");

            if (manual > 0)
                candidates.Add(new Candidate(LineChoice, 0, 0m, manual, string.Empty, 0, null));
        }

        bool Matches(DiscountRule r) => r.Stage == stage && r.MatchesLine(line.ItemId, line.ItemCategoryId, line.Quantity);

        if (line.DiscountRuleSet is { } linePicked)
            candidates.AddRange(RuleCandidates(linePicked, LineChoice, amount, Matches, terms.Rounding.Line, terms.ExchangeRate));

        if (terms.DiscountRuleSet is { } headerPicked)
        {
            var fromHeader = RuleCandidates(headerPicked, HeaderChoice, amount, Matches, terms.Rounding.Line, terms.ExchangeRate).ToList();
            headerSetMatched |= fromHeader.Count > 0;
            candidates.AddRange(fromHeader);
        }

        foreach (var set in automatic)
            candidates.AddRange(RuleCandidates(set, Automatic, amount, Matches, terms.Rounding.Line, terms.ExchangeRate));

        return Best(candidates);
    }

    private static Candidate? PickInvoiceDiscount(
        decimal invoiceAmount, InvoiceDiscountTerms terms, IReadOnlyList<DiscountRuleSet> automatic, ref bool headerSetMatched)
    {
        var candidates = new List<Candidate>();

        if (terms.DiscountType is { } manualType)
        {
            var manual = ManualAmount(manualType, terms.DiscountValue, invoiceAmount, terms.Rounding.Invoice);

            if (manual >= invoiceAmount)
                throw new ArgumentOutOfRangeException(nameof(terms), $"The invoice discount ({manual}) must be less than the invoice amount it applies to ({invoiceAmount}).");

            if (manual > 0)
                candidates.Add(new Candidate(HeaderChoice, 0, 0m, manual, string.Empty, 0, null));
        }

        bool Matches(DiscountRule r) => r.MatchesInvoice(invoiceAmount, terms.ExchangeRate);

        if (terms.DiscountRuleSet is { } headerPicked)
        {
            var fromHeader = RuleCandidates(headerPicked, HeaderChoice, invoiceAmount, Matches, terms.Rounding.Invoice, terms.ExchangeRate).ToList();
            headerSetMatched |= fromHeader.Count > 0;
            candidates.AddRange(fromHeader);
        }

        foreach (var set in automatic)
            candidates.AddRange(RuleCandidates(set, Automatic, invoiceAmount, Matches, terms.Rounding.Invoice, terms.ExchangeRate));

        return Best(candidates);
    }

    private static IEnumerable<Candidate> RuleCandidates(
        DiscountRuleSet set, int tier, decimal amount, Func<DiscountRule, bool> matches, RoundingRule rounding, decimal exchangeRate = 1m) =>
        set.Rules
            .Where(matches)
            .Select(r => new Candidate(tier, r.Specificity + set.Specificity, r.Breakpoint, r.DiscountOn(amount, rounding, exchangeRate), set.Code, r.SortOrder, r.Id))
            .Where(c => c.Amount < amount);

    private static Candidate? Best(List<Candidate> candidates) =>
        candidates
            .OrderByDescending(c => c.Tier)
            .ThenByDescending(c => c.Specificity)
            .ThenByDescending(c => c.Breakpoint)
            .ThenByDescending(c => c.Amount)
            .ThenBy(c => c.SetCode, StringComparer.Ordinal)
            .ThenBy(c => c.SortOrder)
            .FirstOrDefault();

    /// <summary>Shares <paramref name="discount"/> across lines in proportion to what each has left, each
    /// share rounded by the invoice rounding rule; the rounding difference goes to the largest line (the first,
    /// on a tie), so the shares always add back up to exactly the invoice discount.</summary>
    private static decimal[] Allocate(decimal discount, decimal[] amounts, RoundingRule rounding)
    {
        var total = amounts.Sum();
        var shares = amounts.Select(a => rounding.Round(discount * a / total)).ToArray();
        var largest = Array.IndexOf(amounts, amounts.Max());
        shares[largest] += discount - shares.Sum();
        return shares;
    }

    private static decimal ManualAmount(InvoiceDiscountType type, decimal value, decimal amount, RoundingRule rounding) =>
        type == InvoiceDiscountType.Percentage ? rounding.Round(amount * value / 100m) : value;

    private static void ValidateManual(InvoiceDiscountType? type, decimal value, DiscountRuleSet? picked, string owner)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), $"{owner}'s discount cannot be negative.");

        if (type is null && value != 0)
            throw new ArgumentException($"{owner}'s discount value needs a discount type.", nameof(value));

        if (type is { } t && !Enum.IsDefined(t))
            throw new ArgumentException($"{owner}'s discount type is not a recognized value.", nameof(type));

        if (type == InvoiceDiscountType.Percentage && value > 100)
            throw new ArgumentOutOfRangeException(nameof(value), $"{owner}'s percentage discount cannot exceed 100.");

        if (type is not null && picked is not null)
            throw new ArgumentException($"{owner} takes either a manual discount or a discount rule, not both.", nameof(picked));
    }

    private static void ValidatePicked(DiscountRuleSet? picked, DiscountParty party, string owner)
    {
        if (picked is not null && !picked.AppliesTo(party))
        {
            throw new ArgumentException(
                $"Discount '{picked.Code}' does not apply to {owner}: it is inactive, outside its dates, or for another party or direction.", nameof(picked));
        }
    }
}
