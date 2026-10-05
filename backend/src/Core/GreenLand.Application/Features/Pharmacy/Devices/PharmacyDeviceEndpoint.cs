namespace GreenLand.Application.Features.Pharmacy.Devices;

/// <summary>
/// What counts as an endpoint this server can actually POST to (HIS-166).
///
/// <para>
/// <b>What was wrong.</b> The only validation on a device endpoint anywhere in the application was
/// <c>MaximumLength(500)</c> — no scheme, no absolute-URI check. The HTTP adapter's own guard was
/// <c>Uri.TryCreate(..., UriKind.Absolute, ...)</c>, which is scheme-<em>agnostic</em>, so <c>file://</c>,
/// <c>ftp://</c> and <c>ws://</c> passed both gates. <c>HttpClient.SendAsync</c> then throws
/// <see cref="NotSupportedException"/> on such a scheme — <b>out of a method whose entire contract is to
/// return <c>Rejected</c> rather than throw.</b>
/// </para>
///
/// <para>
/// <b>Why one type rather than two rules.</b> The Scope asks that the validator and the adapter agree and
/// that neither depend on the other. Those are two requirements, and they pull in opposite directions if the
/// rule is written twice — two copies agree only until somebody edits one. So the <em>rule</em> lives here
/// once, and the <em>independence</em> is that the adapter still applies it at dispatch time instead of
/// trusting that a validator ran: an endpoint can reach the adapter from a row saved before this existed, a
/// restore, or a direct database edit.
/// </para>
///
/// <para>
/// <b>Hosts are deliberately NOT restricted, and this is where HIS differs from its siblings.</b> A sibling
/// project refuses internal hosts because its webhook targets belong to customers, so anything on the private
/// network is a server-side request forgery. <b>Here the targets are dispensing cabinets, label printers and
/// carousels, which live on the hospital's internal network by definition</b> — a private-range deny-list
/// would refuse the primary use case and permit only the exotic one. The allow-list is therefore the device
/// registry itself: a row exists only because somebody holding <c>pharmacy:devices:govern</c> created it, and
/// this type's job is to check that what they typed is a URL this server can use, not to second-guess where
/// their hardware is.
/// </para>
/// </summary>
public static class PharmacyDeviceEndpoint
{
    /// <summary>The only two schemes <see cref="System.Net.Http.HttpClient"/> can send.</summary>
    public static readonly string[] SupportedSchemes = [Uri.UriSchemeHttp, Uri.UriSchemeHttps];

    public const int MaxLength = 500;

    /// <summary>
    /// Parses an endpoint, or explains why it cannot be used. An absent endpoint is <b>not</b> an error here —
    /// a device may legitimately have none (a simulator, a file-drop transport) — so callers that require one
    /// check for absence themselves, and get a message that says which of the two problems it is.
    /// </summary>
    public static bool TryParse(string? endpoint, out Uri? uri, out string? error)
    {
        uri = null;
        error = null;

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            error = "This device has no usable endpoint configured.";
            return false;
        }

        if (endpoint.Length > MaxLength)
        {
            error = $"A device endpoint may be at most {MaxLength} characters.";
            return false;
        }

        // "://" first: on Linux "/commands" parses as an absolute file:// URI, which would be refused for
        // its scheme and tell whoever typed a bare path the wrong thing (and differently per OS).
        if (!endpoint.Contains("://", StringComparison.Ordinal)
            || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var parsed))
        {
            error = "A device endpoint must be a full absolute URL, for example https://cabinet-3.hospital.local/commands.";
            return false;
        }

        if (!SupportedSchemes.Contains(parsed.Scheme, StringComparer.OrdinalIgnoreCase))
        {
            error = $"A device endpoint must use http or https; '{parsed.Scheme}' cannot be dispatched to.";
            return false;
        }

        // Credentials in the URL are refused rather than carried. This endpoint is written into log lines and
        // command rows by design, and a password in it would be written there too -- the fix for leaking detail
        // into a rejection message would otherwise be undone by the endpoint itself.
        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            error = "A device endpoint must not contain a username or password -- it is recorded in command "
                + "rows and logs. Put the device's credentials in its own adapter instead.";
            return false;
        }

        uri = parsed;

        return true;
    }
}
