using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The PACS viewer seam (spec §41). There is no PACS in this deployment to integrate with, so this
/// is deliberately just the seam: an admin-managed URL template that turns a study's external image
/// reference into a link the imaging tab can open. When a real PACS arrives, configuring one row
/// here lights the viewer up across every chart -- and until then the row simply does not exist,
/// which is the honest state. An embedded DICOM viewer remains out of scope until there is a PACS
/// to talk to.
/// </summary>
public sealed class PacsConfiguration : AuditableEntity
{
    /// <summary>Viewer URL with a <c>{reference}</c> placeholder for the study's external image reference.</summary>
    public string UrlTemplate { get; private set; } = null!;

    public string? DisplayName { get; private set; }

    public bool IsEnabled { get; private set; }

    private PacsConfiguration()
    {
    }

    public static PacsConfiguration Create(string urlTemplate, string? displayName, bool isEnabled)
    {
        Validate(urlTemplate);

        return new PacsConfiguration
        {
            UrlTemplate = urlTemplate.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
            IsEnabled = isEnabled,
        };
    }

    public void Update(string urlTemplate, string? displayName, bool isEnabled)
    {
        Validate(urlTemplate);

        UrlTemplate = urlTemplate.Trim();
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        IsEnabled = isEnabled;
    }

    private static void Validate(string urlTemplate)
    {
        if (string.IsNullOrWhiteSpace(urlTemplate))
            throw new ArgumentException("The URL template is required.", nameof(urlTemplate));

        if (!urlTemplate.Contains("{reference}"))
            throw new ArgumentException("The template must contain a {reference} placeholder.", nameof(urlTemplate));

        // The viewer opens in the clinician's browser: only web schemes make sense, and anything
        // else here would be a link-injection vector.
        if (!urlTemplate.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            && !urlTemplate.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The template must be an http(s) URL.", nameof(urlTemplate));
    }
}
