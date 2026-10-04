using System.Security.Claims;
using GreenLand.Application.Common.Constants;
using Hangfire.Dashboard;

namespace GreenLand.API.Middleware;

/// <summary>
/// Who may open the Hangfire dashboard (HIS-203).
///
/// <para>
/// <b>What this closes.</b> <c>app.UseHangfireDashboard("/hangfire")</c> was mounted with no
/// <c>DashboardOptions</c> and no filter. Hangfire's default authorization allows <b>local requests
/// only</b>, which is not a policy anybody chose here, and the application's own
/// <c>FallbackPolicy = RequireAuthenticatedUser()</c> does not reach it: that governs endpoints routed
/// through ASP.NET authorization, while <c>UseHangfireDashboard</c> is middleware with its own mechanism.
/// The dashboard is not empty — eleven recurring jobs, whose arguments, history and
/// trigger/requeue/delete controls it exposes.
/// </para>
///
/// <para>
/// <b>Why a permission claim rather than a role.</b> The sibling product gates its dashboard on
/// <c>user.IsInRole(...)</c>. That shape does not transfer: <c>JwtTokenService</c> puts <b>permission</b>
/// claims in the token and no role claims at all, so <c>IsInRole</c> would be false for everybody and the
/// filter would look like a policy while being a locked door.
/// </para>
///
/// <para>
/// <b>Which permission, and the gap in the catalogue.</b> <c>admin:audit:read</c> — "Read the security
/// audit trail." It is held by exactly <b>Administrator</b> and <b>Technical Administrator</b>, whose own
/// description is <i>"service/infrastructure configuration as assigned"</i>, which is precisely this
/// audience and nobody else. It is <b>not a perfect fit and that is not glossed</b>: the catalogue has no
/// code for background jobs or system operations, and a dashboard that can trigger, requeue and delete
/// jobs is a write-grade surface gated here on a read-grade grant. A dedicated <c>admin:jobs:manage</c>
/// would say what it means; inventing one was out of this task's scope, so the gap is reported instead.
/// </para>
///
/// <para>
/// <b>Fail closed, deliberately.</b> The access token is a bearer token — only the refresh token is a
/// cookie, and the JWT handler has no <c>OnMessageReceived</c> reading one — so a browser navigating to
/// <c>/hangfire</c> presents no credentials and is refused. That makes the dashboard unreachable from a
/// browser until somebody adds a token-bearing path for it, which is a real operational consequence and
/// the right default: refusing everyone is strictly safer than today's "anyone at the right network
/// position", and the alternative is inventing an authentication route nobody asked for.
/// </para>
/// </summary>
public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    /// <summary>The grant a caller must hold. See the type's own comment for why this one.</summary>
    public const string RequiredPermission = "admin:audit:read";

    public bool Authorize(DashboardContext context) => IsAuthorized(context.GetHttpContext().User);

    /// <summary>
    /// The policy itself, separated from the Hangfire plumbing so it can be tested for what it decides.
    /// <c>DashboardContext</c> is abstract and the concrete one wants a running job storage, so a test that
    /// went through <c>Authorize</c> would be testing Hangfire's wiring rather than this rule.
    /// </summary>
    public static bool IsAuthorized(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true
        && user.HasClaim(GreenLandClaimTypes.Permission, RequiredPermission);
}
