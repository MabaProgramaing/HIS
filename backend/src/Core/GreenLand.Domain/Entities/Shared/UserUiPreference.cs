using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// How a person wants the screens drawn (HIS-070): the colour theme and the layout density. One row
/// per user, created the first time they change either; a user without a row gets the defaults
/// (follow the system, comfortable). The values are the same words the shell uses so the wire
/// shape is the preference itself, not a translation of it.
/// </summary>
public sealed class UserUiPreference : AuditableEntity
{
    public const string ThemeSystem = "system";
    public const string ThemeLight = "light";
    public const string ThemeDark = "dark";

    public const string DensityComfortable = "comfortable";
    public const string DensityCompact = "compact";

    public static readonly IReadOnlyList<string> Themes = [ThemeSystem, ThemeLight, ThemeDark];
    public static readonly IReadOnlyList<string> Densities = [DensityComfortable, DensityCompact];

    public Guid UserId { get; private set; }

    public string Theme { get; private set; } = ThemeSystem;

    public string Density { get; private set; } = DensityComfortable;

    private UserUiPreference()
    {
    }

    public static UserUiPreference Create(Guid userId, string theme, string density)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User is required.", nameof(userId));

        var preference = new UserUiPreference { UserId = userId };
        preference.Set(theme, density);
        return preference;
    }

    public void Set(string theme, string density)
    {
        Theme = Normalise(theme, Themes, nameof(theme));
        Density = Normalise(density, Densities, nameof(density));
    }

    public static bool IsTheme(string? value) => value is not null && Themes.Contains(value.Trim().ToLowerInvariant());

    public static bool IsDensity(string? value) => value is not null && Densities.Contains(value.Trim().ToLowerInvariant());

    private static string Normalise(string value, IReadOnlyList<string> allowed, string paramName)
    {
        var normalised = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (!allowed.Contains(normalised))
            throw new ArgumentException($"'{value}' is not one of: {string.Join(", ", allowed)}.", paramName);

        return normalised;
    }
}
