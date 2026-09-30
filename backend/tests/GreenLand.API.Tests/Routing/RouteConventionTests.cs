using System.Reflection;
using GreenLand.API.Controllers.Pharmacy;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Tests.Routing;

/// <summary>
/// Every controller answers under the version segment every client already asks for (HIS-221).
///
/// <para>
/// <b>What went wrong, because it explains why this is a reflection test and not a list.</b> Seventeen
/// pharmacy controllers were routed <c>api/pharmacy/...</c> with no version segment, while their 240-odd
/// siblings, all 1,655 non-pharmacy routes and <b>all eight frontend environment files</b> use
/// <c>api/v1</c>. <c>nginx.conf</c> proxies <c>/api/</c> with no rewrite, so those calls reached the API
/// unchanged and <b>404'd</b>: 126 actions answering at a URL nothing asked for.
/// </para>
///
/// <para>
/// <b>And it was not drift.</b> The two shapes interleave by creation date — the same worker wrote a
/// versioned and an unversioned controller on the same day — so the template was inherited from whichever
/// sibling file happened to be copied, not from a convention that changed. Nothing stops the next
/// controller picking the wrong parent, which is the whole reason this test exists.
/// </para>
///
/// <para>
/// <b>Discovery is by reflection over the API assembly, deliberately.</b> A hard-coded list of the 313
/// controllers that exist today cannot fail for the controller nobody has written yet, and that is the
/// only failure this is meant to catch. The population assertion below is what stops a broken selector
/// from turning the test into a no-op over an empty set.
/// </para>
/// </summary>
public class RouteConventionTests
{
    /// <summary>
    /// The prefix, spelled exactly as the 1,655 compliant routes spell it. `{version:apiVersion}` is the
    /// constraint `AddApiVersioning` registers; a controller that hard-codes `api/v1/` would resolve for
    /// v1 and vanish the day a v2 ships, so the token has to be the token.
    /// </summary>
    private const string RequiredPrefix = "api/v{version:apiVersion}/";

    private static List<Type> Controllers() =>
        typeof(PharmacyAttachmentsController).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                           && typeof(ControllerBase).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void EveryController_IsRoutedUnderTheVersionSegment()
    {
        var controllers = Controllers();

        // A population this size is the point: if the selector broke, the assertion below would pass over
        // an empty set and this file would be worse than nothing.
        Assert.True(
            controllers.Count >= 290,
            $"Only {controllers.Count} controllers were found; the selector is wrong, and an empty set "
            + "would make the assertion below vacuous.");

        var offenders = controllers
            .Select(type => new
            {
                Type = type,
                Template = type.GetCustomAttribute<RouteAttribute>(inherit: false)?.Template,
            })
            .Where(x => x.Template is null || !x.Template.StartsWith(RequiredPrefix, StringComparison.Ordinal))
            .Select(x => $"  {x.Type.FullName} -> {x.Template ?? "(no class-level [Route])"}")
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"These controllers are not routed under '{RequiredPrefix}', so every endpoint on them answers "
            + "at a URL no client asks for -- all eight frontend environment files send api/v1, and "
            + "nginx.conf proxies /api/ with no rewrite, so the call 404s rather than failing loudly:"
            + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void EveryController_CarriesExactlyOneClassLevelRoute()
    {
        // The companion half. The check above reads the FIRST [Route] it finds; a controller carrying two
        // would have one of them silently unexamined, so a second attribute has to be a failure here
        // rather than a hole there.
        var offenders = Controllers()
            .Where(type => type.GetCustomAttributes<RouteAttribute>(inherit: false).Count() != 1)
            .Select(type => $"  {type.FullName} -> {type.GetCustomAttributes<RouteAttribute>(inherit: false).Count()} [Route] attributes")
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "A controller must carry exactly one class-level [Route]; with more than one, the convention "
            + "check above examines only the first and the others go unchecked:"
            + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }
}
