using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GreenLand.API.Middleware;

/// <summary>
/// Caches the response for a write endpoint keyed by the client-supplied Idempotency-Key header,
/// so a retried request (e.g. after a timed-out response) replays the original result instead of
/// executing the command twice. Requests without the header pass through unaffected.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : Attribute, IAsyncActionFilter
{
    private const string HeaderName = "Idempotency-Key";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var key) || string.IsNullOrWhiteSpace(key))
        {
            await next();
            return;
        }

        var cache = context.HttpContext.RequestServices.GetRequiredService<ICacheService>();
        var cacheKey = $"idempotency:{context.HttpContext.Request.Path}:{key}";

        var cached = await cache.GetAsync<CachedResponse>(cacheKey, context.HttpContext.RequestAborted);

        if (cached is not null)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ObjectResult(
                JsonSerializer.Deserialize<object>(cached.Body))
            {
                StatusCode = cached.StatusCode
            };
            return;
        }

        var executedContext = await next();

        if (executedContext.Result is Microsoft.AspNetCore.Mvc.ObjectResult { StatusCode: >= 200 and < 300 } objectResult)
        {
            await cache.SetAsync(
                cacheKey,
                new CachedResponse(objectResult.StatusCode ?? 200, JsonSerializer.Serialize(objectResult.Value)),
                CacheDuration,
                context.HttpContext.RequestAborted);
        }
    }

    private sealed record CachedResponse(int StatusCode, string Body);
}
