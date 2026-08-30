using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Defaults to unrestricted (null) -- a test exercising spec §31 row-level scoping sets
/// <see cref="RestrictedFacilityId"/> to the facility it wants the fake caller confined to.</summary>
public sealed class FakeCurrentUserFacilityScopeResolver : ICurrentUserFacilityScopeResolver
{
    public Guid? RestrictedFacilityId { get; set; }

    public Task<Guid?> ResolveRestrictedFacilityIdAsync(CancellationToken cancellationToken) => Task.FromResult(RestrictedFacilityId);
}
