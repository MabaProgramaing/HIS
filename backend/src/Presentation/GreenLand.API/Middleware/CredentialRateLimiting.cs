using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace GreenLand.API.Middleware;

/// <summary>
/// Rate limits for the endpoints that take a credential: login, MFA verify, forgot/reset password,
/// passkey login. Two dimensions, because each one alone leaves a hole -- per IP stops one machine
/// hammering many accounts, per identifier stops many machines hammering one account -- and the
/// general 300/min per IP that everything else gets is enough for credential stuffing at five
/// guesses a second.
///
/// The per-IP bucket is the <c>credentials</c> endpoint policy. The per-identifier bucket has to be a
/// second limiter, because an endpoint carries one policy: it is chained into the global limiter and
/// applies itself only to requests whose endpoint carries that policy. Both are sliding windows so a
/// burst at the boundary of a fixed window cannot double the allowance.
///
/// The identifier comes from the request body, which has to be read before model binding and before
/// the limiter runs; <see cref="CredentialIdentifierMiddleware"/> does that once, buffers the body so
/// the controller can still bind it, and leaves the lower-cased identifier in <c>HttpContext.Items</c>.
/// </summary>
public static class CredentialRateLimiting
{
    public const string PolicyName = "credentials";

    public const string IdentifierItemKey = "GreenLand.CredentialIdentifier";

    /// <summary>Attempts from one IP across all credential endpoints, per minute.</summary>
    public const int PermitsPerIp = 10;

    /// <summary>Attempts against one identifier (username, e-mail, challenge token) from anywhere, per minute.</summary>
    public const int PermitsPerIdentifier = 5;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private static readonly string[] IdentifierProperties = ["username", "email", "mfaChallengeToken", "challengeToken", "token"];

    public static bool IsCredentialEndpoint(HttpContext httpContext) =>
        httpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == PolicyName;

    /// <summary>The per-IP policy an endpoint opts into with <c>[EnableRateLimiting("credentials")]</c>.</summary>
    public static RateLimitPartition<string> PerIpPartition(HttpContext httpContext) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: "credentials-ip:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous"),
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = PermitsPerIp,
                Window = Window,
                SegmentsPerWindow = 6,
                QueueLimit = 0,
            });

    /// <summary>
    /// The per-identifier limiter, for chaining into the global limiter. Requests that are not
    /// credential attempts, or that carry no identifier, are not limited here at all.
    /// </summary>
    public static PartitionedRateLimiter<HttpContext> PerIdentifierLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        {
            if (!IsCredentialEndpoint(httpContext)
                || httpContext.Items[IdentifierItemKey] is not string identifier)
            {
                return RateLimitPartition.GetNoLimiter(string.Empty);
            }

            return RateLimitPartition.GetSlidingWindowLimiter(
                partitionKey: "credentials-id:" + identifier,
                factory: _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = PermitsPerIdentifier,
                    Window = Window,
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                });
        });

    /// <summary>
    /// 429 with a Retry-After the client can act on. Without it a well-behaved client has nothing to
    /// wait for and retries immediately, which is the behaviour the limit exists to stop. A lease the
    /// sliding window refuses outright carries no retry-after of its own (only a queued one does), so
    /// the header falls back to the window length -- conservative, but never absent.
    /// </summary>
    public static ValueTask OnRejected(OnRejectedContext context, CancellationToken cancellationToken)
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))
            : (int)Window.TotalSeconds;

        context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString();

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Pulls the identifier out of a JSON body: <c>username</c>, <c>email</c>, <c>mfaChallengeToken</c>,
    /// <c>challengeToken</c> or <c>token</c>, whichever the endpoint's request carries. Null when the
    /// body is not JSON, or names none of them.
    /// </summary>
    public static string? ExtractIdentifier(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var document = JsonDocument.Parse(body);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String)
                    continue;

                if (IdentifierProperties.Any(name => string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    var value = property.Value.GetString()?.Trim();
                    return string.IsNullOrEmpty(value) ? null : value.ToLowerInvariant();
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON, or malformed: model binding will refuse it; nothing to key a limit on.
        }

        return null;
    }
}

/// <summary>
/// Reads the credential identifier off the request body ahead of the rate limiter (see
/// <see cref="CredentialRateLimiting"/>). Bodies are capped: a credential request is a few hundred
/// bytes, and reading more than that just to find a username is how a limiter becomes the thing
/// that is easiest to flood.
/// </summary>
public sealed class CredentialIdentifierMiddleware(RequestDelegate next)
{
    private const int MaxBodyBytes = 16 * 1024;

    public async Task InvokeAsync(HttpContext httpContext)
    {
        if (CredentialRateLimiting.IsCredentialEndpoint(httpContext)
            && httpContext.Request.ContentLength is null or <= MaxBodyBytes)
        {
            httpContext.Request.EnableBuffering(MaxBodyBytes);

            using var reader = new StreamReader(httpContext.Request.Body, leaveOpen: true);
            var body = await reader.ReadToEndAsync(httpContext.RequestAborted);
            httpContext.Request.Body.Position = 0;

            if (CredentialRateLimiting.ExtractIdentifier(body) is { } identifier)
                httpContext.Items[CredentialRateLimiting.IdentifierItemKey] = identifier;
        }

        await next(httpContext);
    }
}
