using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Maps a <see cref="PayrollComponentType"/> (or one specific <see cref="PayrollComponent"/>) to a
/// GL account code, optionally scoped by cost center (spec §58). Account fields are free text -- no Chart
/// of Accounts entity exists anywhere in this build to foreign-key against, so this stays an HR-editable
/// reference table a human keys real account codes into.</summary>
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
