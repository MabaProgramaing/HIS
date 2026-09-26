using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Maps a <see cref="PayrollComponentType"/> (or one specific <see cref="PayrollComponent"/>) to a
/// GL account code, optionally scoped by cost center (spec §58).
///
/// <para>
/// <b>Corrected (HIS-231): a chart of accounts DOES exist.</b> This summary used to say "no Chart of
/// Accounts entity exists anywhere in this build to foreign-key against", and that has not been true since
/// <c>Billing.Account</c> shipped -- with <c>Code</c>, <c>IsActive</c> and <c>IsPostingAccount</c>, and a
/// posting path that checks all three before money touches an account. The fields are still stored as text
/// rather than a foreign key, and that is now a deliberate remainder rather than an absence:
/// <c>CreatePayrollAccountMappingCommandHandler</c> resolves the code against <c>Accounts</c> and refuses
/// one that does not exist, is inactive, or is a header. A real foreign key is a migration and is banked
/// as a follow-up.
/// </para>
///
/// <para>
/// <b>Whether payroll should POST into that ledger is a separate, undecided question</b> and is tracked as
/// such -- nothing here posts anything, and this task did not change that.
/// </para>
/// </summary>
public sealed class PayrollAccountMapping : AuditableEntity
{
    public PayrollComponentType? ComponentType { get; private set; }

    public Guid? PayrollComponentId { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public string AccountCode { get; private set; } = null!;

    public string AccountName { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private PayrollAccountMapping()
    {
    }

    public static PayrollAccountMapping Create(
        PayrollComponentType? componentType, Guid? payrollComponentId, Guid? costCenterId, string accountCode, string accountName)
    {
        if (componentType is null && payrollComponentId is null)
            throw new ArgumentException("Either a component type or a specific payroll component is required.", nameof(componentType));

        if (string.IsNullOrWhiteSpace(accountCode))
            throw new ArgumentException("Account code is required.", nameof(accountCode));

        if (string.IsNullOrWhiteSpace(accountName))
            throw new ArgumentException("Account name is required.", nameof(accountName));

        return new PayrollAccountMapping
        {
            ComponentType = componentType,
            PayrollComponentId = payrollComponentId,
            CostCenterId = costCenterId,
            AccountCode = accountCode.Trim(),
            AccountName = accountName.Trim(),
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
