using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts;

/// <summary>Resolves the rule-set codes behind the discount ids stored on invoices, in two queries for a
/// whole page of invoices, so lists can show "SUMMER10" rather than an id.</summary>
public sealed class DiscountCodeLookup
{
    private readonly IReadOnlyDictionary<Guid, string> _setCodes;
    private readonly IReadOnlyDictionary<Guid, string> _ruleSetCodes;

    private DiscountCodeLookup(IReadOnlyDictionary<Guid, string> setCodes, IReadOnlyDictionary<Guid, string> ruleSetCodes)
    {
        _setCodes = setCodes;
        _ruleSetCodes = ruleSetCodes;
    }

    public static async Task<DiscountCodeLookup> LoadAsync(
        IApplicationDbContext dbContext, IEnumerable<Guid?> ruleSetIds, IEnumerable<Guid?> ruleIds, CancellationToken cancellationToken)
    {
        var setIds = ruleSetIds.OfType<Guid>().Distinct().ToList();
        var distinctRuleIds = ruleIds.OfType<Guid>().Distinct().ToList();

        var setCodes = setIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.DiscountRuleSets.AsNoTracking()
                .Where(s => setIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Code, cancellationToken);

        var ruleSetCodes = distinctRuleIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.DiscountRules.AsNoTracking()
                .Where(r => distinctRuleIds.Contains(r.Id))
                .Join(dbContext.DiscountRuleSets.AsNoTracking(), r => r.DiscountRuleSetId, s => s.Id, (r, s) => new { r.Id, s.Code })
                .ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);

        return new DiscountCodeLookup(setCodes, ruleSetCodes);
    }

    public string? SetCode(Guid? ruleSetId) => ruleSetId is { } id ? _setCodes.GetValueOrDefault(id) : null;

    public string? RuleSetCode(Guid? ruleId) => ruleId is { } id ? _ruleSetCodes.GetValueOrDefault(id) : null;
}
