using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetCurrentUserProfile;

/// <summary>No IRequirePermission: this reads the caller's own account, not gated behind an admin permission.</summary>
public sealed record GetCurrentUserProfileQuery : IQuery<Result<CurrentUserProfileDto>>, ISelfScopedRequest;

/// <summary>
/// <paramref name="FacilityId"/> / <paramref name="FacilityName"/>: the facility the caller belongs to
/// through their current position -- what a module shell shows as "your facility". Null for a
/// caller with no linked employee. Whether it also *restricts* them is each module's own permission
/// (e.g. <c>inventory:reports:cross-facility:read</c>), which the client already holds in the token.
/// </summary>
public sealed record CurrentUserProfileDto(
    Guid UserId,
    string Username,
    bool IsMfaEnabled,
    IReadOnlyCollection<string> Roles,
    Guid? FacilityId = null,
    string? FacilityName = null,
    string? FacilityArabicName = null);
