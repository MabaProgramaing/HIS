using System.Security.Claims;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Constants;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// Who may open the Hangfire dashboard (HIS-203).
///
/// <para>
/// <b>What was wrong.</b> <c>app.UseHangfireDashboard("/hangfire")</c> was mounted with no
/// <c>DashboardOptions</c> and no filter anywhere in the backend. The application's own
/// <c>FallbackPolicy = RequireAuthenticatedUser()</c> does not cover it — that governs endpoints routed
/// through ASP.NET authorization, and <c>UseHangfireDashboard</c> is middleware with its own mechanism —
/// so the one thing standing between the internet and eleven recurring jobs' arguments, history and
/// trigger/requeue/delete controls was the deployment edge.
/// </para>
///
/// <para>
/// <b>Why these tests exercise the filter directly.</b> The filter is the whole policy; booting the
/// application to reach it would need its database, which R-002 forbids in a Verify.
/// </para>
/// </summary>
public class HangfireDashboardAuthorizationTests
{
    private static bool Authorize(ClaimsPrincipal user) => HangfireDashboardAuthorizationFilter.IsAuthorized(user);

    private static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

    private static ClaimsPrincipal SignedInWith(params string[] permissions) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "someone"),
                .. permissions.Select(p => new Claim(GreenLandClaimTypes.Permission, p)),
            ],
            authenticationType: "TestAuth"));

    [Fact]
    public void AnUnauthenticatedVisitor_IsRefused()
    {
        Assert.False(Authorize(Anonymous()));
    }

    [Fact]
    public void AnAdministratorPrincipal_IsAllowed()
    {
        Assert.True(Authorize(SignedInWith(HangfireDashboardAuthorizationFilter.RequiredPermission)));
    }

    [Fact]
    public void AnOrdinarySignedInUser_IsRefused()
    {
        // Being signed in is not the policy. A pharmacist with a valid token holds none of the admin
        // grants, and a dashboard that can delete a recurring job is not a pharmacy screen.
        Assert.False(Authorize(SignedInWith("pharmacy:orders:read", "emr:medications:read")));
    }

    [Fact]
    public void AUserHoldingAnotherAdminGrant_IsStillRefused()
    {
        // The filter checks one specific code, not "anything starting with admin:". Somebody who may
        // assign roles has no business triggering background jobs unless they also hold this grant.
        Assert.False(Authorize(SignedInWith("admin:users:read", "admin:roles:assign")));
    }

    [Fact]
    public void ThePermissionItGatesOn_IsPinned_AndExistsInTheSeededCatalogue()
    {
        // Pins the code so a rename is a deliberate act rather than a silent one.
        Assert.Equal("admin:audit:read", HangfireDashboardAuthorizationFilter.RequiredPermission);

        // AND checks the catalogue, which this test could not do when it was written (HIS-215). HIS-203 had
        // to verify it by hand -- IdentitySeeder's catalogue is internal and InternalsVisibleTo named only
        // GreenLand.Application.Tests, which cannot see this filter -- and honestly renamed the test from
        // _Exists to _IsPinned rather than leave the overclaim standing. Widening the attribute to this
        // project is what lets the stronger half come back.
        //
        // The two halves are different claims and both are worth keeping: pinning catches a silent rename,
        // and the catalogue check catches a code no seed row creates -- which would be the HIS-202 defect
        // one layer down, refusing everybody while looking like a working policy.
        Assert.Contains(
            HangfireDashboardAuthorizationFilter.RequiredPermission,
            GreenLand.Persistence.Seed.IdentitySeeder.PermissionCatalog.Select(p => p.Code));
    }

    [Fact]
    public void ANullPrincipal_IsRefused()
    {
        // Defensive, and cheap: an unauthenticated middleware pipeline can hand over a null User.
        Assert.False(HangfireDashboardAuthorizationFilter.IsAuthorized(null));
    }
}
