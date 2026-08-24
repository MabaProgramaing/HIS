using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An HR-editable leave-type catalog entry (spec §46: "support unlimited leave types") -- not a
/// fixed enum, since the spec explicitly rejects a closed list. <see cref="IsPaid"/> is the one behavioral
/// flag every leave type actually needs; anything else about how a type behaves (entitlement, accrual,
/// approval, ...) lives on the <see cref="LeavePolicy"/> matched to it, not here.</summary>
public sealed class LeaveType : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsPaid { get; private set; }

    public bool IsActive { get; private set; }

    private LeaveType()
    {
    }

    public static LeaveType Create(string code, string name, bool isPaid, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Leave type code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Leave type name is required.", nameof(name));

        return new LeaveType
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsPaid = isPaid,
            IsActive = true
        };
    }

    public void Update(string name, bool isPaid, string? arabicName)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Leave type name is required.", nameof(name));

        Name = name.Trim();
        IsPaid = isPaid;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
