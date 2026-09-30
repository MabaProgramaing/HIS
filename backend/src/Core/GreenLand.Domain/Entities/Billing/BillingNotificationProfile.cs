using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which language a person wants their Billing notifications in (the templates are bilingual, Ar/En).</summary>
public sealed class BillingNotificationProfile : AuditableEntity
{
    public const string English = "en";
    public const string Arabic = "ar";

    public Guid AppUserId { get; private set; }

    public string Language { get; private set; } = English;

    private BillingNotificationProfile()
    {
    }

    public static bool IsSupported(string? language) => language is English or Arabic;

    public static BillingNotificationProfile Create(Guid appUserId, string language)
    {
        if (appUserId == Guid.Empty)
            throw new ArgumentException("A user is required.", nameof(appUserId));

        if (!IsSupported(language))
            throw new ArgumentException("Language must be 'en' or 'ar'.", nameof(language));

        return new BillingNotificationProfile { AppUserId = appUserId, Language = language };
    }

    public void SetLanguage(string language)
    {
        if (!IsSupported(language))
            throw new ArgumentException("Language must be 'en' or 'ar'.", nameof(language));

        Language = language;
    }
}
