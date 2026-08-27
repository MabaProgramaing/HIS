using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A salesperson (spec §19 Sales Representatives) a <see cref="SalesInvoice"/> can be
/// attributed to for revenue/commission reporting. Deliberately no Sales Team/Territory in this
/// slice -- a flat list of salespeople, each with their own flat <see cref="CommissionPercentage"/>,
/// is the simplest version of §19 that's still real; team/territory rollups and tiered/rule-based
/// commission (§19's "Commission Rules") are documented follow-ups.</summary>
public sealed class Salesperson : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Email { get; private set; }

    public decimal CommissionPercentage { get; private set; }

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
}
