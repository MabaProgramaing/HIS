using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Defaults to unrestricted (null) -- a test exercising spec §60 data-scope permissions sets
/// <see cref="RestrictedBranchId"/>/<see cref="RestrictedCompanyId"/> to what it wants the fake caller confined to.</summary>
public sealed class FakeBillingDataScopeResolver : IBillingDataScopeResolver
{
    public Guid? RestrictedBranchId { get; set; }

    public Guid? RestrictedCompanyId { get; set; }

    public Task<Guid?> ResolveRestrictedBranchIdAsync(CancellationToken cancellationToken) => Task.FromResult(RestrictedBranchId);

    public Task<Guid?> ResolveRestrictedCompanyIdAsync(CancellationToken cancellationToken) => Task.FromResult(RestrictedCompanyId);
}
