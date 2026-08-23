using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// User-Agent is client-supplied and attacker-influenceable — this is a display/context signal
/// for the session list, never an identity or security credential.
/// </summary>
public sealed record ParsedUserAgent(
    string? Browser, string? BrowserVersion, string? OperatingSystem, string? OperatingSystemVersion, SessionDeviceType DeviceType);

public interface IUserAgentParser
{
    ParsedUserAgent Parse(string? userAgent);
}
