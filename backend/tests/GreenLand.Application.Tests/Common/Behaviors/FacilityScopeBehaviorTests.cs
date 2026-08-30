using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Spec §31/§106 row-level report scoping: <see cref="FacilityScopeBehavior{TRequest,TResponse}"/> is the
/// single chokepoint every <see cref="IFacilityScopedReportQuery"/> report passes through, so a bug here
/// would silently leave every report unrestricted (or, worse, restricted to the wrong facility) application-
/// wide. Mirrors <see cref="ApproverIdentityBehaviorTests"/>'s rigor: every branch is exercised, including
/// proving the inner <c>next()</c> delegate genuinely receives the overridden request.
/// </summary>
public sealed class FacilityScopeBehaviorTests
{
    private sealed record ScopedQuery(Guid? FacilityId) : IRequest<Result>, IFacilityScopedReportQuery
    {
        public Guid? FacilityId { get; set; } = FacilityId;
    }

    private sealed record PlainQuery : IRequest<Result>;

    [Fact]
    public async Task Handle_RestrictionApplies_OverridesFacilityIdBeforeCallingNext()
    {
        var restrictedFacilityId = Guid.NewGuid();
        var resolver = new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = restrictedFacilityId };
        var behavior = new FacilityScopeBehavior<ScopedQuery, Result>(resolver);
        var request = new ScopedQuery(FacilityId: Guid.NewGuid()); // client asked for a different facility
        Guid? facilityIdSeenByHandler = null;

        Task<Result> Next(CancellationToken ct)
        {
            facilityIdSeenByHandler = request.FacilityId;
            return Task.FromResult(Result.Success());
        }

        var result = await behavior.Handle(request, Next, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(restrictedFacilityId, facilityIdSeenByHandler);
        Assert.Equal(restrictedFacilityId, request.FacilityId);
    }

    [Fact]
    public async Task Handle_NoRestriction_LeavesClientSuppliedFacilityIdUnchanged()
    {
        var resolver = new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = null };
        var behavior = new FacilityScopeBehavior<ScopedQuery, Result>(resolver);
        var clientFacilityId = Guid.NewGuid();
        var request = new ScopedQuery(FacilityId: clientFacilityId);

        var result = await behavior.Handle(request, _ => Task.FromResult(Result.Success()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(clientFacilityId, request.FacilityId);
    }

    [Fact]
    public async Task Handle_NoRestriction_LeavesNullFacilityIdUnchanged()
    {
        var resolver = new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = null };
        var behavior = new FacilityScopeBehavior<ScopedQuery, Result>(resolver);
        var request = new ScopedQuery(FacilityId: null);

        await behavior.Handle(request, _ => Task.FromResult(Result.Success()), CancellationToken.None);

        Assert.Null(request.FacilityId);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingIFacilityScopedReportQuery_AlwaysPassesThrough()
    {
        var resolver = new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = Guid.NewGuid() };
        var behavior = new FacilityScopeBehavior<PlainQuery, Result>(resolver);
        var expected = Result.Success();
        var invoked = false;

        Task<Result> Next(CancellationToken ct)
        {
            invoked = true;
            return Task.FromResult(expected);
        }

        var result = await behavior.Handle(new PlainQuery(), Next, CancellationToken.None);

        Assert.True(invoked);
        Assert.Same(expected, result);
    }
}
