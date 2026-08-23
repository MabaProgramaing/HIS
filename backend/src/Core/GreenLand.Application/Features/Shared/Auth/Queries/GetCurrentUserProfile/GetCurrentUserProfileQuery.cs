using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetCurrentUserProfile;

/// <summary>No IRequirePermission: this reads the caller's own account, not gated behind an admin permission.</summary>
public sealed record GetCurrentUserProfileQuery : IQuery<Result<CurrentUserProfileDto>>;

public sealed record CurrentUserProfileDto(Guid UserId, string Username, bool IsMfaEnabled, IReadOnlyCollection<string> Roles);
