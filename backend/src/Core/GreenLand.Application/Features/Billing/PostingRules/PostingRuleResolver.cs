using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PostingRules;

/// <summary>
/// Resolves the Debit/Credit account for a business event from its configured <see cref="PostingRule"/>
/// (spec §83) when a caller leaves one unspecified, shared by every command that supports this instead of
/// each reimplementing the same lookup. Never overrides an explicit account the caller did supply -- the
/// rule is a fallback, not a replacement, so nothing already relying on explicit accounts changes behavior.
/// </summary>
public static class PostingRuleResolver
{
    public sealed record Resolved(Guid? DebitAccountId, Guid? CreditAccountId, string? MissingSide);

    public static async Task<Resolved> ResolveAsync(
        IApplicationDbContext dbContext, string @event, Guid? explicitDebitAccountId, Guid? explicitCreditAccountId, CancellationToken cancellationToken)
    {
        if (explicitDebitAccountId is not null && explicitCreditAccountId is not null)
            return new Resolved(explicitDebitAccountId, explicitCreditAccountId, null);

        var rule = await dbContext.PostingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Event == @event && r.IsActive, cancellationToken);

        var debitAccountId = explicitDebitAccountId ?? rule?.DebitAccountId;
        var creditAccountId = explicitCreditAccountId ?? rule?.CreditAccountId;

        var missingSide = debitAccountId is null ? "debit" : creditAccountId is null ? "credit" : null;

        return new Resolved(debitAccountId, creditAccountId, missingSide);
    }

    /// <summary>The same explicit-wins-else-rule fallback, for the rule's tax account. Null when neither
    /// supplies one -- only an error for a document that actually carries tax.</summary>
    public static async Task<Guid?> ResolveTaxAccountAsync(
        IApplicationDbContext dbContext, string @event, Guid? explicitTaxAccountId, CancellationToken cancellationToken)
    {
        if (explicitTaxAccountId is not null)
            return explicitTaxAccountId;

        return await dbContext.PostingRules.AsNoTracking()
            .Where(r => r.Event == @event && r.IsActive)
            .Select(r => r.TaxAccountId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public static Error NoAccountError(string missingSide, string @event) => Error.Validation(
        "PostingRule.NoAccountConfigured",
        $"No {missingSide} account was specified and no active posting rule for '{@event}' configures one.");
}
