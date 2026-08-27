using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An imprest petty cash fund (spec §29): a fixed-float cash box held by a custodian, linked
/// to a GL <see cref="Account"/> that carries its balance -- the same subledger-over-a-GL-account
/// shape <see cref="BankAccount"/> already established. <see cref="ImprestAmount"/> is the authorized
/// float level a <see cref="PettyCashTransactionType.Replenishment"/> tops the fund back up to; it is
/// informational only here (not enforced) -- the application layer's application-specific commands
/// decide how much to actually fund/replenish.</summary>
public sealed class PettyCashFund : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string CustodianName { get; private set; } = null!;

    public Guid FundAccountId { get; private set; }

    public decimal ImprestAmount { get; private set; }

    public bool IsActive { get; private set; } = true;

    private PettyCashFund()
    {
    }

    public static PettyCashFund Create(string code, string name, string custodianName, Guid fundAccountId, decimal imprestAmount)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Petty cash fund code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Petty cash fund name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(custodianName))
            throw new ArgumentException("Custodian name is required.", nameof(custodianName));

        if (fundAccountId == Guid.Empty)
            throw new ArgumentException("A linked GL account is required.", nameof(fundAccountId));

        if (imprestAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(imprestAmount), "Imprest amount cannot be negative.");

        return new PettyCashFund
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            CustodianName = custodianName.Trim(),
            FundAccountId = fundAccountId,
            ImprestAmount = imprestAmount
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
