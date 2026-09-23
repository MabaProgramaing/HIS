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
/// all made here, and the only collaborator is the cache.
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

    private static ActionExecutingContext Request(ICacheService cache, string path, string? idempotencyKey)
    {
        var services = new ServiceCollection();
        services.AddSingleton(cache);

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
}
