using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Defaults to unrestricted (null) -- a test exercising spec §31 row-level scoping sets
/// <see cref="RestrictedFacilityId"/> to the facility it wants the fake caller confined to.</summary>
public sealed class FakeCurrentUserFacilityScopeResolver : ICurrentUserFacilityScopeResolver
{
    public Guid? RestrictedFacilityId { get; set; }

    /// <summary>The permission code the last call asked about, so a test can assert which one a query uses.</summary>
    public string? LastCrossFacilityPermissionCode { get; private set; }

    public Task<Guid?> ResolveRestrictedFacilityIdAsync(CancellationToken cancellationToken) =>
        Task.FromResult(RestrictedFacilityId);

    public Task<Guid?> ResolveRestrictedFacilityIdAsync(
        string crossFacilityPermissionCode, CancellationToken cancellationToken)
    {
        LastCrossFacilityPermissionCode = crossFacilityPermissionCode;
        return Task.FromResult(RestrictedFacilityId);
    }

    public Guid? HomeFacilityId { get; set; }

    public Task<Guid?> ResolveHomeFacilityIdAsync(CancellationToken cancellationToken) =>
        Task.FromResult(HomeFacilityId ?? RestrictedFacilityId);
}
