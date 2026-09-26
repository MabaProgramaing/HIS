using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A salesperson (spec §19 Sales Representatives) a <see cref="SalesInvoice"/> can be
/// attributed to for revenue/commission reporting. <see cref="SalesTerritoryId"/> and
/// <see cref="SalesTeamId"/> are both assigned after the fact via <c>AssignSalespersonToTerritory</c>
/// / <c>AssignSalespersonToTeam</c>, not at <see cref="Create"/> time -- the same after-the-fact-
/// dimension pattern this codebase already established for <c>SalesInvoice.SalespersonId</c> itself.
/// <see cref="CommissionPercentage"/> is the flat rate used when a salesperson has no
/// <see cref="CommissionRule"/>s of their own -- see that entity's remarks for how a tiered rate
/// overrides it.</summary>
public sealed class Salesperson : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Email { get; private set; }

    public decimal CommissionPercentage { get; private set; }

    public Guid? SalesTerritoryId { get; private set; }

    public Guid? SalesTeamId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private Salesperson()
    {
    }

    public static Salesperson Create(string code, string name, string? email, decimal commissionPercentage)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Salesperson code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Salesperson name is required.", nameof(name));

        if (commissionPercentage < 0 || commissionPercentage > 100)
            throw new ArgumentOutOfRangeException(nameof(commissionPercentage), "Commission percentage must be between 0 and 100.");

        return new Salesperson
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            CommissionPercentage = commissionPercentage
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    public void AssignTerritory(Guid? salesTerritoryId) => SalesTerritoryId = salesTerritoryId;

    public void AssignTeam(Guid? salesTeamId) => SalesTeamId = salesTeamId;
}
