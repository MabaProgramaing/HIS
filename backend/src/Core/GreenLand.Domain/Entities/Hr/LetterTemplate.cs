using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A reusable letter body with <c>{{Placeholder}}</c> tokens (spec §94), merged against real
/// employee/position/contract data when a letter is generated.</summary>
public sealed class LetterTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public LetterType LetterType { get; private set; }

    public string BodyTemplate { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private LetterTemplate()
    {
    }

    public static LetterTemplate Create(string code, string name, LetterType letterType, string bodyTemplate)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(bodyTemplate))
            throw new ArgumentException("Body template is required.", nameof(bodyTemplate));

        return new LetterTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            LetterType = letterType,
            BodyTemplate = bodyTemplate,
            IsActive = true
        };
    }

    public void Update(string name, LetterType letterType, string bodyTemplate)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(bodyTemplate))
            throw new ArgumentException("Body template is required.", nameof(bodyTemplate));

        Name = name.Trim();
        LetterType = letterType;
        BodyTemplate = bodyTemplate;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
