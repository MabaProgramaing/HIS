using System.Security.Claims;
using GreenLand.API.Authentication;
using GreenLand.API.Middleware;
using Microsoft.AspNetCore.Http;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// An API key is a long-lived secret in someone else's configuration, so it is confined to Billing no matter
/// what scopes it carries. A person signed in with a token is untouched.
/// </summary>
public class ApiKeyContainmentMiddlewareTests
{
    private static async Task<(bool ReachedNext, int Status)> RunAsync(string path, bool viaApiKey)
    {
        var reached = false;
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Response.Body = new MemoryStream();

        var claims = new List<Claim> { new(ClaimTypes.Name, "someone") };

        if (viaApiKey)
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.AuthMethodClaim, ApiKeyAuthenticationDefaults.AuthMethodValue));

        http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

        await new ApiKeyContainmentMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        }).InvokeAsync(http);

        return (reached, http.Response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/billing/sales-invoices")]
    [InlineData("/api/v1/billing/customers/3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData("/api/v1.0/billing/reports/trial-balance")]
    [InlineData("/API/V1/BILLING/sales-invoices")]
    [InlineData("/api/v1/billing")]
    public async Task AnApiKey_ReachesTheBillingApi(string path)
    {
        var (reached, _) = await RunAsync(path, viaApiKey: true);

        Assert.True(reached);
    }

    [Theory]
    [InlineData("/api/v1/integrations/client-applications")]
    [InlineData("/api/v1/inventory/items")]
    [InlineData("/api/v1/hr/employees")]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/admin/users")]
    [InlineData("/api/v1/billingx/anything")]
    [InlineData("/api/v1/x/billing/sales-invoices")]
    [InlineData("/api/v1/billing-secrets")]
    [InlineData("/")]
    public async Task AnApiKey_IsRefusedEverywhereElse_WithoutReachingTheEndpoint(string path)
    {
        var (reached, status) = await RunAsync(path, viaApiKey: true);

        Assert.False(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, status);
    }

    [Theory]
    [InlineData("/api/v1/integrations/client-applications")]
    [InlineData("/api/v1/inventory/items")]
    [InlineData("/api/v1/billing/sales-invoices")]
    public async Task APersonSignedInWithAToken_IsNeverRestricted(string path)
    {
        var (reached, _) = await RunAsync(path, viaApiKey: false);

        Assert.True(reached);
    }
}
