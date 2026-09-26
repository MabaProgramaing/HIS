using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GreenLand.API.Middleware;

/// <summary>
/// Caches the response for a write endpoint keyed by the caller and the client-supplied Idempotency-Key
/// header, so a retried request (e.g. after a timed-out response) replays the original result instead of
/// executing the command twice. Requests without the header pass through unaffected.
///
/// <para>
/// <b>THE CALLER IS PART OF THE KEY, AND BEFORE HIS-236 IT WAS NOT.</b> The key was
/// <c>idempotency:{path}:{header}</c> — no identity anywhere, and <c>CacheService</c> adds none of its own
/// (<i>"keys are stored as-is"</i>). So two authenticated users who sent the same header value to the same
/// path within 24 hours shared one entry: <b>the second user's request never reached the handler and came
/// back 2xx carrying the first user's response body.</b> In this product that is a medication order, an
/// expense claim or an HR document that reported success and did not happen. No attacker is needed — any
/// client deriving its key deterministically (a sequence number, a payload hash, a date) collides
/// systematically across users, and nothing constrains the header's format.
/// </para>
///
/// <para>
/// <b>The user id alone, not the facility.</b> A user belongs to one identity whichever facility they are
/// acting in, so the id is already narrower than any tenant key. Adding a facility would narrow it
/// <i>further</i> and break a legitimate replay — the same user retrying after their facility context changed
/// would execute the command twice, which is the failure this filter exists to prevent.
/// </para>
///
/// <para>
/// <b>No identity means no caching, and that is deliberate rather than a fallback.</b> Every endpoint
/// carrying this attribute sits behind <c>[Authorize]</c>, so a null <c>UserId</c> should be unreachable. If
/// it ever happens the filter runs the action and caches <b>nothing</b>: it must never silently return to the
/// old shared-key behaviour, because that is the defect. Executing is the safe direction — the request is
/// performed exactly once and no entry is written that another caller could collide with — and the cost is
/// only that such a caller gets no replay, which is what a request with no header already gets.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : Attribute, IAsyncActionFilter
{
    private const string HeaderName = "Idempotency-Key";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    /// <summary>
    /// The longest header value honoured. Deliberately generous — seven times a GUID — because the point is
    /// to refuse an absurd key rather than to impose a format: a key becomes part of a cache key, and an
    /// unbounded one is an unbounded cache key. Over-long is refused rather than ignored, because a client
    /// that asked for a replay guarantee and silently did not get one is the same class of bug as the one
    /// this filter had.
    /// </summary>
    private const int MaxKeyLength = 256;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var header) || string.IsNullOrWhiteSpace(header))
        {
            await next();
            return;
        }

        var key = header.ToString();

        if (key.Length > MaxKeyLength)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
            {
                code = "Idempotency.KeyTooLong",
                message = $"An {HeaderName} may be at most {MaxKeyLength} characters.",
            });

            return;
        }

        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUserService>();

        if (currentUser.UserId is not { } userId)
        {
            // Run it, cache nothing. See the class summary: never fall back to a key another caller shares.
            await next();
            return;
        }

        var cache = context.HttpContext.RequestServices.GetRequiredService<ICacheService>();
        var cacheKey = $"idempotency:{userId}:{context.HttpContext.Request.Path}:{key}";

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
