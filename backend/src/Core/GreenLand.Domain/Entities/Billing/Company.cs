using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A legal entity of the group, and the GL dimension that says which one a journal entry line belongs to
/// (spec §7, §47). The companies share one chart of accounts and one base currency; a company's own books are the
/// lines tagged with it. Transactions between companies carry the other company as trading partner
/// (<see cref="JournalEntryLine.IntercompanyPartnerId"/>, <see cref="IntercompanyTransaction"/>), which the
/// intercompany reconciliation and the consolidation worksheet use (spec §49-50). The spec doesn't describe companies
/// as hierarchical, so this has no parent reference (unlike <see cref="CostCenter"/>).</summary>
public sealed class Company : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    /// <summary>The extra currency this company's financial statements are also shown in (spec §44 Reporting
    /// Currency), alongside the group's one shared base currency -- e.g. a subsidiary that books in its own base
    /// currency but whose parent wants figures translated to the currency it reports in. Null means no translation
    /// is offered; every figure stays in base currency, as before this existed.</summary>
    public string? ReportingCurrencyCode { get; private set; }

    private Company()
    {
    }

    public static Company Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Company code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Company name is required.", nameof(name));

        return new Company
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    public void SetReportingCurrency(string? currencyCode) =>
        ReportingCurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? null : currencyCode.Trim().ToUpperInvariant();
}
