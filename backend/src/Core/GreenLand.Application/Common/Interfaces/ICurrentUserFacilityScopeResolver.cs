namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Spec §31/§106 follow-up: resolves whether the current caller's report visibility should be restricted
/// to a single facility -- <see cref="ICurrentUserService"/> carries no facility concept of its own, so
/// every report's FacilityId filter was previously an optional, client-supplied query parameter, never
/// derived from the caller's own assignment.
/// </summary>
public interface ICurrentUserFacilityScopeResolver
{
    /// <summary>
    /// The facility to restrict the caller to, or <c>null</c> if no restriction applies -- either because
    /// the caller holds <c>hr:reports:cross-facility:read</c> (corporate/multi-facility roles), or has no
    /// linked employee at all (a pure system/service account, left unrestricted rather than locked out --
    /// there is nothing to restrict them BY), or their current position carries no facility.
    /// </summary>
    Task<Guid?> ResolveRestrictedFacilityIdAsync(CancellationToken cancellationToken);

    /// <summary>As above, but for a module that gates cross-facility reads on its own permission.</summary>
    Task<Guid?> ResolveRestrictedFacilityIdAsync(
        string crossFacilityPermissionCode, CancellationToken cancellationToken);

    /// <summary>
    /// The facility the caller belongs to through their current position, regardless of any
    /// cross-facility permission -- what the shell shows as "your facility". Null for a caller with no
    /// linked employee or whose position carries no facility.
    /// </summary>
    Task<Guid?> ResolveHomeFacilityIdAsync(CancellationToken cancellationToken);
}
