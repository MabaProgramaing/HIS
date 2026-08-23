using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetMySessions;

/// <summary>No IRequirePermission: this lists the caller's own active refresh-token families (devices/sessions), not gated behind an admin permission.</summary>
public sealed record GetMySessionsQuery : IQuery<Result<IReadOnlyCollection<SessionDto>>>;

public sealed record SessionDto(
    Guid FamilyId,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt,
    string? LastKnownIp);
