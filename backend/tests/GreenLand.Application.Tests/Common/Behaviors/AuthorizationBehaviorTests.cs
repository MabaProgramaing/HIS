using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// <see cref="AuthorizationBehavior{TRequest,TResponse}"/> is the single MediatR pipeline behavior enforcing
/// <see cref="IRequirePermission"/> for every command/query in the entire HR module (hundreds of them) --
/// confirmed via grep to have had zero dedicated test coverage before this file. A bug here would silently
/// bypass authorization application-wide, so every branch is exercised for real: a request that opts in via
/// <see cref="IRequirePermission"/> vs. one that doesn't (proving the opt-in shape works both ways, per the
/// class's own doc comment), an authenticated-and-permitted caller vs. authenticated-but-forbidden vs. not
/// authenticated at all, and -- critically -- every short-circuit case proves the inner <c>next()</c> delegate
/// was genuinely never invoked (a spy on <c>next</c>, not just an inspection of the final result shape).
/// Both a bare <see cref="Result"/> and a <see cref="Result{TValue}"/> response are covered, since
/// <see cref="ResultFactory.CreateFailure{TResponse}"/>'s reflection-based generic plumbing is exactly the
/// kind of thing that looks fine at compile time but can misbehave at runtime for one shape and not the other.
/// </summary>
public sealed class AuthorizationBehaviorTests
{
    private const string RequiredPermission = "Hr.Test.DoSomething";

    private sealed record PermissionGatedCommand(string PermissionCode) : IRequest<Result>, IRequirePermission;

    private sealed record PermissionGatedQuery(string PermissionCode) : IRequest<Result<string>>, IRequirePermission;

    private sealed record PlainCommand : IRequest<Result>;

    private static (RequestHandlerDelegate<TResponse> Next, Func<bool> WasInvoked) SpyNext<TResponse>(TResponse response)
        where TResponse : Result
    {
        var invoked = false;

        Task<TResponse> Next(CancellationToken ct)
        {
            invoked = true;
            return Task.FromResult(response);
        }

        return (Next, () => invoked);
    }

    [Fact]
    public async Task Handle_PermissionGatedCommand_CallerHasPermission_InvokesNextAndReturnsItsResultUnchanged()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = [RequiredPermission] };
        var behavior = new AuthorizationBehavior<PermissionGatedCommand, Result>(currentUser);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PermissionGatedCommand(RequiredPermission), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Handle_PermissionGatedQuery_CallerHasPermission_InvokesNextAndReturnsItsResultUnchanged()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = [RequiredPermission] };
        var behavior = new AuthorizationBehavior<PermissionGatedQuery, Result<string>>(currentUser);
        var expected = Result.Success("real-handler-payload");
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PermissionGatedQuery(RequiredPermission), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
        Assert.True(result.IsSuccess);
        Assert.Equal("real-handler-payload", result.Value);
    }

    [Fact]
    public async Task Handle_PermissionGatedCommand_CallerLacksPermission_ReturnsForbiddenAndNeverInvokesNext()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = [] };
        var behavior = new AuthorizationBehavior<PermissionGatedCommand, Result>(currentUser);
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PermissionGatedCommand(RequiredPermission), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Forbidden", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_PermissionGatedQuery_CallerLacksPermission_ReturnsTypedForbiddenFailureAndNeverInvokesNext()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = [] };
        var behavior = new AuthorizationBehavior<PermissionGatedQuery, Result<string>>(currentUser);
        var (next, wasInvoked) = SpyNext(Result.Success("should-never-be-seen"));

        var result = await behavior.Handle(new PermissionGatedQuery(RequiredPermission), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Forbidden", result.FirstError.Code);

        // ResultFactory.CreateFailure<Result<string>> must produce a genuinely typed Result<string> failure
        // (reflection-built via Result.Failure<TValue>), not merely something that satisfies the TResponse : Result
        // constraint at compile time -- accessing .Value on it must still throw the normal failed-result guard.
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public async Task Handle_CallerNotAuthenticated_ReturnsUnauthenticatedAndNeverInvokesNext()
    {
        var currentUser = new FakeCurrentUserService { IsAuthenticated = false };
        var behavior = new AuthorizationBehavior<PermissionGatedCommand, Result>(currentUser);
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PermissionGatedCommand(RequiredPermission), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CallerNotAuthenticatedAndAlsoLacksPermission_ReportsUnauthenticatedNotForbidden()
    {
        // Unauthenticated must win over the permission check -- an anonymous caller should learn that they
        // are not logged in, not learn (via a Forbidden response) that the permission they lack even exists.
        var currentUser = new FakeCurrentUserService { IsAuthenticated = false, GrantedPermissions = [] };
        var behavior = new AuthorizationBehavior<PermissionGatedCommand, Result>(currentUser);
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PermissionGatedCommand(RequiredPermission), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingIRequirePermission_AlwaysPassesThrough_EvenWhenCallerHasNoPermissions()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = [] };
        var behavior = new AuthorizationBehavior<PlainCommand, Result>(currentUser);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PlainCommand(), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingIRequirePermission_PassesThroughEvenWhenCallerIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUserService { IsAuthenticated = false };
        var behavior = new AuthorizationBehavior<PlainCommand, Result>(currentUser);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PlainCommand(), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }
}
