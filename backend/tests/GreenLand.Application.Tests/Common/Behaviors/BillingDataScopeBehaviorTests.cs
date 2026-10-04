using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Spec §60 Data Scope Permissions: <see cref="BillingDataScopeBehavior{TRequest,TResponse}"/> is the single
/// chokepoint every <see cref="IBranchScopedQuery"/>/<see cref="ICompanyScopedQuery"/> billing list passes
/// through, so a bug here would silently leave every one of them unrestricted (or restricted to the wrong
/// branch/company) application-wide. Mirrors <c>FacilityScopeBehaviorTests</c>'s rigor.
/// </summary>
public sealed class BillingDataScopeBehaviorTests
{
    private sealed record ScopedQuery(Guid? BranchId, Guid? CompanyId) : IRequest<Result>, IBranchScopedQuery, ICompanyScopedQuery
    {
        public Guid? BranchId { get; set; } = BranchId;

        public Guid? CompanyId { get; set; } = CompanyId;
    }

    private sealed record PlainQuery : IRequest<Result>;

    [Fact]
    public async Task Handle_BranchRestrictionApplies_OverridesBranchIdBeforeCallingNext()
    {
        var restrictedBranchId = Guid.NewGuid();
        var resolver = new FakeBillingDataScopeResolver { RestrictedBranchId = restrictedBranchId };
        var behavior = new BillingDataScopeBehavior<ScopedQuery, Result>(resolver);
        var request = new ScopedQuery(BranchId: Guid.NewGuid(), CompanyId: null); // client asked for a different branch
        Guid? branchIdSeenByHandler = null;

        Task<Result> Next(CancellationToken ct)
        {
            branchIdSeenByHandler = request.BranchId;
            return Task.FromResult(Result.Success());
        }

        var result = await behavior.Handle(request, Next, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(restrictedBranchId, branchIdSeenByHandler);
        Assert.Equal(restrictedBranchId, request.BranchId);
    }

    [Fact]
    public async Task Handle_CompanyRestrictionApplies_OverridesCompanyIdIndependentlyOfBranch()
    {
        var restrictedCompanyId = Guid.NewGuid();
        var resolver = new FakeBillingDataScopeResolver { RestrictedCompanyId = restrictedCompanyId };
        var behavior = new BillingDataScopeBehavior<ScopedQuery, Result>(resolver);
        var request = new ScopedQuery(BranchId: null, CompanyId: Guid.NewGuid());

        await behavior.Handle(request, _ => Task.FromResult(Result.Success()), CancellationToken.None);

        Assert.Equal(restrictedCompanyId, request.CompanyId);
        Assert.Null(request.BranchId); // no branch restriction was configured
    }

    [Fact]
    public async Task Handle_NoRestriction_LeavesClientSuppliedValuesUnchanged()
    {
        var resolver = new FakeBillingDataScopeResolver();
        var behavior = new BillingDataScopeBehavior<ScopedQuery, Result>(resolver);
        var (clientBranchId, clientCompanyId) = (Guid.NewGuid(), Guid.NewGuid());
        var request = new ScopedQuery(clientBranchId, clientCompanyId);

        await behavior.Handle(request, _ => Task.FromResult(Result.Success()), CancellationToken.None);

        Assert.Equal(clientBranchId, request.BranchId);
        Assert.Equal(clientCompanyId, request.CompanyId);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingEitherInterface_AlwaysPassesThrough()
    {
        var resolver = new FakeBillingDataScopeResolver { RestrictedBranchId = Guid.NewGuid(), RestrictedCompanyId = Guid.NewGuid() };
        var behavior = new BillingDataScopeBehavior<PlainQuery, Result>(resolver);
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
