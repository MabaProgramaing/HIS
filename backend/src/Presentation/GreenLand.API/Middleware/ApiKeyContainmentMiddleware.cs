using System.Text.RegularExpressions;
using GreenLand.API.Authentication;

namespace GreenLand.API.Middleware;

/// <summary>
/// An API key is a long-lived secret that lives in someone else's configuration, so it is confined to the
/// area it was issued for: Billing. Everything else -- integration management, identity, every other module --
/// refuses it outright, before any permission check, no matter what scopes it carries.
/// </summary>
public sealed partial class ApiKeyContainmentMiddleware(RequestDelegate next)
{
    [GeneratedRegex(@"^/api/v[0-9.]+/billing(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex BillingPath();

    public async Task InvokeAsync(HttpContext context)
    {
        var isApiKey = context.User.FindFirst(ApiKeyAuthenticationDefaults.AuthMethodClaim)?.Value == ApiKeyAuthenticationDefaults.AuthMethodValue;

        if (isApiKey && !BillingPath().IsMatch(context.Request.Path.Value ?? string.Empty))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
                title = "Auth.ApiKeyOutOfScope",
                status = 403,
                detail = "API keys can only be used with the Billing API.",
            });

            return;
        }

        await next(context);
    }
}
