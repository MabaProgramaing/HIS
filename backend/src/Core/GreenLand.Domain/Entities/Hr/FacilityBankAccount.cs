using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A bank account a <see cref="Facility"/> actually disburses payroll from (spec §129
/// "Bank Accounts") -- distinct from <see cref="Employee.BankAccountNumber"/>/<see cref="Employee.BankName"/>,
/// which are the *receiving* employee account already snapshotted onto
/// <see cref="PayrollBankPaymentLine.BankAccountNumberSnapshot"/>. A facility can have more than one (e.g.
/// separate accounts per currency/purpose), so this is a plain one-to-many, not a Facility-owned singleton --
/// matching <see cref="CostCenter"/>'s own "lean facility-scoped master data" shape.</summary>
public sealed class FacilityBankAccount : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public string BankName { get; private set; } = null!;

    public string AccountNumber { get; private set; } = null!;

    public string? Iban { get; private set; }

    public bool IsActive { get; private set; }

    private FacilityBankAccount()
    {
    }

    public static FacilityBankAccount Create(Guid facilityId, string bankName, string accountNumber, string? iban = null)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (string.IsNullOrWhiteSpace(bankName))
            throw new ArgumentException("Bank name is required.", nameof(bankName));

        if (string.IsNullOrWhiteSpace(accountNumber))
            throw new ArgumentException("Account number is required.", nameof(accountNumber));

        return new FacilityBankAccount
        {
            FacilityId = facilityId,
            BankName = bankName.Trim(),
            AccountNumber = accountNumber.Trim(),
            Iban = string.IsNullOrWhiteSpace(iban) ? null : iban.Trim(),
            IsActive = true
        };
    }

    public void Update(string bankName, string accountNumber, string? iban)
    {
        if (string.IsNullOrWhiteSpace(bankName))
            throw new ArgumentException("Bank name is required.", nameof(bankName));

        if (string.IsNullOrWhiteSpace(accountNumber))
            throw new ArgumentException("Account number is required.", nameof(accountNumber));

        BankName = bankName.Trim();
        AccountNumber = accountNumber.Trim();
        Iban = string.IsNullOrWhiteSpace(iban) ? null : iban.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
