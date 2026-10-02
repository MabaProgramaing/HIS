using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for tagging which employee a journal entry line is attributable to
/// (spec §7) -- e.g. an expense claim or a commission accrual. Deliberately separate from HR's own
/// <c>Employee</c> (which carries the full employment record) the same way <see cref="CostCenter"/> is
/// kept separate from HR's own -- this is a lightweight GL-tagging label, not a payroll/HR entity, and
/// this codebase keeps each module's domain entities independent of one another.</summary>
public sealed class Employee : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private Employee()
    {
    }

    public static Employee Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Employee code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Employee name is required.", nameof(name));

        return new Employee
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
