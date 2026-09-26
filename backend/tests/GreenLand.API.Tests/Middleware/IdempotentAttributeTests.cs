using GreenLand.API.Middleware;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// The replay guard behind 371 write endpoints, which had no tests of its own. What matters is the
/// contract a client relies on when it retries a request it never saw the answer to: the command runs
/// once, and the second call gets the first call's answer back rather than a second execution.
///
/// Exercised on the filter directly rather than through a server -- the decisions worth pinning are
/// all made here, and the only collaborators are the cache and the caller's identity.
///
/// <para>
/// HIS-236 added the caller to the key. Before it the key was <c>idempotency:{path}:{header}</c> with
/// no identity at all, so two users who sent the same header value to the same path inside the
/// 24-hour window shared one entry -- the second user's request never ran and came back carrying the
/// first user's body. The tests below cover both halves: a second user must EXECUTE, and the SAME
/// user retrying must still REPLAY, because that is the feature.
/// </para>
/// </summary>
public class IdempotentAttributeTests
{
    private sealed class InMemoryCache : ICacheService
    {
        private readonly Dictionary<string, object?> _entries = [];

        public int Writes { get; private set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_entries.TryGetValue(key, out var v) ? (T?)v : default);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            _entries[key] = value;
            Writes++;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubCurrentUser(Guid? userId) : ICurrentUserService
    {
        public Guid? UserId { get; } = userId;

        public Guid? SessionId => null;

        public string? Username => "stub";

        public bool IsAuthenticated => userId is not null;

        public IReadOnlyCollection<string> Permissions => [];

        public string? IpAddress => null;

        public bool HasPermission(string permissionCode) => true;
    }

    /// <summary>One arbitrary caller, for the tests that are not about identity.</summary>
    private static readonly Guid SomeUser = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AnotherUser = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ActionExecutingContext Request(
        ICacheService cache, string path, string? idempotencyKey, Guid? userId = null) =>
        RequestAs(cache, path, idempotencyKey, new StubCurrentUser(userId ?? SomeUser));

    /// <summary>
    /// A request whose caller has no identity. A separate helper rather than passing null to
    /// <c>Request</c>, because that parameter defaults to <see cref="SomeUser"/> — so a null there means
    /// "the test does not care who" and would have silently covered the wrong case.
    /// </summary>
    private static ActionExecutingContext RequestWithNoCaller(ICacheService cache, string path, string? idempotencyKey) =>
        RequestAs(cache, path, idempotencyKey, new StubCurrentUser(null));

    private static ActionExecutingContext RequestAs(
        ICacheService cache, string path, string? idempotencyKey, ICurrentUserService currentUser)
    {
        var services = new ServiceCollection();
        services.AddSingleton(cache);
        services.AddSingleton(currentUser);

        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        http.Request.Path = path;

        if (idempotencyKey is not null)
            http.Request.Headers["Idempotency-Key"] = idempotencyKey;

        var actionContext = new ActionContext(http, new RouteData(), new ControllerActionDescriptor());
        return new ActionExecutingContext(actionContext, [], new Dictionary<string, object?>(), controller: null!);
    }

    /// <summary>Runs the filter, counting how many times the action itself was invoked.</summary>
    private static async Task<(IActionResult? Result, int Invocations)> RunAsync(
        ActionExecutingContext context, IActionResult actionResult)
    {
        var invocations = 0;

        await new IdempotentAttribute().OnActionExecutionAsync(context, () =>
        {
            invocations++;
            var executed = new ActionExecutedContext(context, [], controller: null!) { Result = actionResult };
            return Task.FromResult(executed);
        });

        return (context.Result ?? actionResult, invocations);
    }

    [Fact]
    public async Task A_retry_with_the_same_key_replays_instead_of_running_the_action_again()
    {
        var cache = new InMemoryCache();

        var first = await RunAsync(Request(cache, "/api/v1/pharmacy/returns", "key-1"), new OkObjectResult(new { id = 7 }));
        Assert.Equal(1, first.Invocations);

        var second = await RunAsync(Request(cache, "/api/v1/pharmacy/returns", "key-1"), new OkObjectResult(new { id = 99 }));

        Assert.Equal(0, second.Invocations);
        var replayed = Assert.IsType<ObjectResult>(second.Result);
        Assert.Equal(200, replayed.StatusCode);
    }

    [Fact]
    public async Task Without_the_header_every_call_runs_and_nothing_is_cached()
    {
        var cache = new InMemoryCache();

        var first = await RunAsync(Request(cache, "/api/v1/hr/grievances", null), new OkObjectResult(new { id = 1 }));
        var second = await RunAsync(Request(cache, "/api/v1/hr/grievances", null), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, first.Invocations);
        Assert.Equal(1, second.Invocations);
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public async Task A_blank_header_is_treated_as_absent_rather_than_as_a_key()
    {
        var cache = new InMemoryCache();

        var first = await RunAsync(Request(cache, "/api/v1/hr/goals", "   "), new OkObjectResult(new { id = 1 }));
        var second = await RunAsync(Request(cache, "/api/v1/hr/goals", "   "), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, second.Invocations);
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public async Task The_same_key_on_a_different_path_is_a_different_request()
    {
        var cache = new InMemoryCache();

        await RunAsync(Request(cache, "/api/v1/hr/goals", "shared-key"), new OkObjectResult(new { id = 1 }));
        var other = await RunAsync(Request(cache, "/api/v1/hr/promotions", "shared-key"), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, other.Invocations);
    }

    [Fact]
    public async Task A_failed_call_is_not_cached_so_the_retry_is_a_real_attempt()
    {
        // The point of the status check: caching a 409 would make a conflict permanent for 24 hours,
        // and the client would never get through even once the conflict was resolved.
        var cache = new InMemoryCache();

        await RunAsync(Request(cache, "/api/v1/hr/expense-claims", "key-2"), new ConflictObjectResult(new { error = "nope" }));
        Assert.Equal(0, cache.Writes);

        var retry = await RunAsync(Request(cache, "/api/v1/hr/expense-claims", "key-2"), new OkObjectResult(new { id = 5 }));

        Assert.Equal(1, retry.Invocations);
    }

    [Fact]
    public async Task Two_different_keys_on_one_path_are_two_requests()
    {
        var cache = new InMemoryCache();

        await RunAsync(Request(cache, "/api/v1/hr/goals", "key-a"), new OkObjectResult(new { id = 1 }));
        var second = await RunAsync(Request(cache, "/api/v1/hr/goals", "key-b"), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, second.Invocations);
        Assert.Equal(2, cache.Writes);
    }

    // ---- the caller is part of the key (HIS-236) ---------------------------------------------------

    [Fact]
    public async Task A_second_user_with_the_same_key_on_the_same_path_runs_its_own_command()
    {
        // THE defect. Before HIS-236 this returned the first user's body with ZERO invocations, so the
        // second user's medication order, expense claim or HR document reported success and did not happen.
        var cache = new InMemoryCache();

        var first = await RunAsync(
            Request(cache, "/api/v1/pharmacy/returns", "shared-key", SomeUser), new OkObjectResult(new { id = 1 }));

        Assert.Equal(1, first.Invocations);

        var second = await RunAsync(
            Request(cache, "/api/v1/pharmacy/returns", "shared-key", AnotherUser), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, second.Invocations);

        // Two entries, not one: each caller has its own.
        Assert.Equal(2, cache.Writes);
    }

    [Fact]
    public async Task The_same_user_retrying_still_replays_which_is_the_whole_feature()
    {
        // The control that must not regress. Narrowing the key is only correct if it does not narrow past
        // the case the filter exists for.
        var cache = new InMemoryCache();

        await RunAsync(Request(cache, "/api/v1/hr/expense-claims", "key-1", SomeUser), new OkObjectResult(new { id = 1 }));

        var retry = await RunAsync(
            Request(cache, "/api/v1/hr/expense-claims", "key-1", SomeUser), new OkObjectResult(new { id = 2 }));

        Assert.Equal(0, retry.Invocations);
        Assert.Equal(1, cache.Writes);
    }

    [Fact]
    public async Task A_caller_with_no_identity_runs_the_action_and_caches_nothing()
    {
        // Every [Idempotent] endpoint is behind [Authorize], so this should be unreachable. What matters is
        // what happens if it ever is: the action RUNS, so the request is performed exactly once, and nothing
        // is written -- the filter can never fall back to a key another caller would share.
        var cache = new InMemoryCache();

        var first = await RunAsync(
            RequestWithNoCaller(cache, "/api/v1/hr/goals", "key-x"), new OkObjectResult(new { id = 1 }));

        var second = await RunAsync(
            RequestWithNoCaller(cache, "/api/v1/hr/goals", "key-x"), new OkObjectResult(new { id = 2 }));

        Assert.Equal(1, first.Invocations);
        Assert.Equal(1, second.Invocations);
        Assert.Equal(0, cache.Writes);
    }

    [Fact]
    public async Task An_absurdly_long_key_is_refused_rather_than_ignored()
    {
        // Refused, not silently dropped: a client that asked for a replay guarantee and quietly did not get
        // one is the same class of bug as the shared key this task fixed. 256 is seven times a GUID.
        var cache = new InMemoryCache();

        var result = await RunAsync(
            Request(cache, "/api/v1/hr/goals", new string('k', 257), SomeUser), new OkObjectResult(new { id = 1 }));

        Assert.Equal(0, result.Invocations);
        Assert.Equal(0, cache.Writes);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task A_key_at_the_limit_is_still_honoured()
    {
        // The boundary, so the bound cannot drift into refusing what it is meant to accept.
        var cache = new InMemoryCache();

        var result = await RunAsync(
            Request(cache, "/api/v1/hr/goals", new string('k', 256), SomeUser), new OkObjectResult(new { id = 1 }));

        Assert.Equal(1, result.Invocations);
        Assert.Equal(1, cache.Writes);
    }
}
