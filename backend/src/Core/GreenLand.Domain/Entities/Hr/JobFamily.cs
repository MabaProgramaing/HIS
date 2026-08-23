using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

public sealed class JobFamily : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; }

    private JobFamily()
    {
    }

    public static JobFamily Create(string code, string name, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Job family code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Job family name is required.", nameof(name));

        return new JobFamily
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
