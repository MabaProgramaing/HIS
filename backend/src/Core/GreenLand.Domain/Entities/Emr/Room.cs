using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Room within a ward (spec §8).</summary>
public sealed class Room : AuditableEntity
{
    public Guid WardId { get; private set; }

    public string Code { get; private set; } = null!;

    public string? NameEn { get; private set; }

    public bool IsActive { get; private set; }

    private Room()
    {
    }

    public static Room Create(Guid wardId, string code, string? nameEn = null)
    {
        if (wardId == Guid.Empty)
            throw new ArgumentException("Ward is required.", nameof(wardId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        return new Room
        {
            WardId = wardId,
            Code = code.Trim().ToUpperInvariant(),
            NameEn = string.IsNullOrWhiteSpace(nameEn) ? null : nameEn.Trim(),
            IsActive = true,
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
