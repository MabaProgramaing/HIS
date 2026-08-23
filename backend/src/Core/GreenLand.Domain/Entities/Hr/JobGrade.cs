using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

public sealed class JobGrade : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    /// <summary>Ordering/comparison rank -- lower is junior, higher is senior. Not tied to salary; see Salary Structures (Compensation phase).</summary>
    public int Level { get; private set; }

    public bool IsActive { get; private set; }

    private JobGrade()
    {
    }

    public static JobGrade Create(string code, string name, int level, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Job grade code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Job grade name is required.", nameof(name));

        return new JobGrade
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Level = level,
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
