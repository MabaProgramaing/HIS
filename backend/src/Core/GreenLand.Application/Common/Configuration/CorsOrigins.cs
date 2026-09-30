namespace GreenLand.Application.Common.Configuration;

/// <summary>
/// Which origins the API answers cross-origin requests from (HIS-204).
///
/// <para>
/// <b>What was wrong.</b> <c>Program.cs</c> read the origins as
/// <c>GetSection("Cors:AllowedOrigins").Get&lt;string[]&gt;() ?? ["http://localhost:4200"]</c>, and the key
/// is defined <b>nowhere</b> — not in <c>appsettings.json</c>, not in <c>appsettings.Development.json</c>,
/// not in <c>docker-compose.yml</c>, not in any workflow. So the fallback was not a development
/// convenience: <b>it was the production policy</b>, and the one origin production trusted was a
/// developer's Angular dev server.
/// </para>
///
/// <para>
/// <b>The impact is latent, not live, and this is sized accordingly.</b> The application and the API sit
/// behind one origin in production the way nginx serves them, which is what the cookie- and
/// BroadcastChannel-based SSO needs, so the default policy never engages today. This is a tidy-up against
/// a future topology change.
/// </para>
///
/// <para>
/// <b>Why a function here rather than a few lines in <c>Program.cs</c>.</b> It is the decision, and a
/// decision that cannot be tested is a decision nobody can check. It takes no ASP.NET types — a
/// configured list and a flag in, a list out — so it costs the Application layer nothing.
/// </para>
/// </summary>
public static class CorsOrigins
{
    /// <summary>The Angular dev server, which is the only thing this fallback was ever for.</summary>
    public const string DevelopmentOrigin = "http://localhost:4200";

    /// <summary>
    /// The origins to trust.
    ///
    /// <para>
    /// A configured list always wins. With nothing configured, Development gets the dev server as before
    /// — a local run with no key still reaches the Angular app — and <b>Production gets nothing</b>.
    /// </para>
    ///
    /// <para>
    /// <b>Production gets an empty list rather than a startup failure, and that is a deliberate choice.</b>
    /// The estate has a model for refusing to start (CuraTrack's signing-key guard, and HIS-195's own
    /// dev-secret branch), but this key is absent from every deployment path today, so a guard would turn
    /// a policy that never engages into an outage on the next boot of every existing host. An empty list
    /// is fail-closed instead: an unconfigured production host permits <b>no</b> cross-origin request,
    /// which is the safe answer and the true one, rather than silently permitting a laptop.
    /// </para>
    ///
    /// <para>
    /// The key is also written into <c>appsettings.json</c> as an empty array, so it is discoverable by
    /// somebody looking for it rather than only by somebody reading <c>Program.cs</c>.
    /// </para>
    /// </summary>
    public static string[] Resolve(string[]? configured, bool isDevelopment)
    {
        var supplied = (configured ?? [])
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin.Trim())
            .ToArray();

        if (supplied.Length > 0)
            return supplied;

        return isDevelopment ? [DevelopmentOrigin] : [];
    }
}
