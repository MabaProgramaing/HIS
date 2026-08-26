using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class Supplier : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? ContactEmail { get; private set; }

    public string? ContactPhone { get; private set; }

    public bool IsActive { get; private set; }

    private Supplier()
    {
    }

    public static Supplier Create(
        string code,
        string name,
        string? contactEmail = null,
        string? contactPhone = null,
        string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Supplier code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));

        return new Supplier
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim(),
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? contactEmail, string? contactPhone, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
        ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
