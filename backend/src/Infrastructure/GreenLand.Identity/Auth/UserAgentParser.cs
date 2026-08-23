using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using UAParser;

namespace GreenLand.Identity.Auth;

/// <summary>Wraps UAParser -- a reliable, regularly updated regex database -- rather than hand-rolled User-Agent parsing. Device-type classification is a best-effort heuristic on top of it (the library itself only reports family/brand/model, not a desktop/mobile/tablet/bot bucket).</summary>
public sealed class UserAgentParser : IUserAgentParser
{
    private static readonly Parser Parser = Parser.GetDefault();

    public ParsedUserAgent Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return new ParsedUserAgent(null, null, null, null, SessionDeviceType.Unknown);

        var client = Parser.Parse(userAgent);

        var browser = NullIfOther(client.UA.Family);
        var browserVersion = FormatVersion(client.UA.Major, client.UA.Minor);
        var os = NullIfOther(client.OS.Family);
        var osVersion = FormatVersion(client.OS.Major, client.OS.Minor);

        return new ParsedUserAgent(browser, browserVersion, os, osVersion, ClassifyDeviceType(userAgent, client));
    }

    private static SessionDeviceType ClassifyDeviceType(string userAgent, ClientInfo client)
    {
        if (client.Device.Family == "Spider" || userAgent.Contains("bot", StringComparison.OrdinalIgnoreCase))
            return SessionDeviceType.Bot;

        if (userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("Tablet", StringComparison.OrdinalIgnoreCase))
            return SessionDeviceType.Tablet;

        var isKnownMobileOs = client.OS.Family is "iOS" or "Android" or "Windows Phone";

        if (isKnownMobileOs || (client.Device.Family != "Other" && userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)))
            return SessionDeviceType.Mobile;

        var isKnownDesktopOs = client.OS.Family is "Windows" or "Mac OS X" or "Linux" or "Ubuntu" or "Chrome OS" or "Fedora";

        return isKnownDesktopOs ? SessionDeviceType.Desktop : SessionDeviceType.Unknown;
    }

    private static string? NullIfOther(string? family) => string.IsNullOrEmpty(family) || family == "Other" ? null : family;

    private static string? FormatVersion(string? major, string? minor)
    {
        if (string.IsNullOrEmpty(major))
            return null;

        return string.IsNullOrEmpty(minor) ? major : $"{major}.{minor}";
    }
}
