using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetMySessions;

/// <summary>No IRequirePermission: this lists the caller's own sessions/devices, not gated behind an admin permission.</summary>
public sealed record GetMySessionsQuery : IQuery<Result<IReadOnlyCollection<SessionDto>>>, ISelfScopedRequest;

public sealed record SessionDeviceDto(string? Browser, string? BrowserVersion, string? OperatingSystem, string? OperatingSystemVersion, string DeviceType);

public sealed record SessionNetworkDto(string? Ip);

public sealed record SessionDto(
    Guid Id,
    bool IsCurrent,
    string Status,
    SessionDeviceDto Device,
    SessionNetworkDto Network,
    DateTimeOffset AuthenticatedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset AbsoluteExpiresAt,
    string AuthenticationMethod,
    bool MfaCompleted);
