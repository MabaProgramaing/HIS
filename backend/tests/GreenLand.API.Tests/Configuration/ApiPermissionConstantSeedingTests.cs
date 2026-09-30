using System.Reflection;
using GreenLand.API.Middleware;
using GreenLand.Persistence.Seed;

namespace GreenLand.API.Tests.Configuration;

/// <summary>
/// Every permission constant declared in <c>GreenLand.API</c> names a permission the seeder creates
/// (HIS-215). The other half of HIS-202's guard, on the far side of an assembly boundary.
///
/// <para>
/// <b>What HIS-202 built and where it stopped.</b> That task shipped
/// <c>DemandedPermissionCodeSeedingTests</c>, which reflects over the Application assembly and asserts that
/// every code an <c>IRequirePermission</c> request demands is one <c>IdentitySeeder</c>'s catalogue creates —
/// a code no seed row creates can be granted to nobody, so <b>every call to that endpoint is refused for
/// every user</b> and it looks like a working policy.
/// </para>
///
/// <para>
/// <b>Its reach was bounded by an assembly attribute, which is the defect this file closes.</b>
/// <c>IdentitySeeder</c>'s catalogue is <c>internal</c> and <c>InternalsVisibleTo</c> named only
/// <c>GreenLand.Application.Tests</c>. <c>HangfireDashboardAuthorizationFilter</c> lives in
/// <c>GreenLand.API</c>, so its permission was outside the guard <i>by construction</i> — and HIS-203, which
/// wrote that filter, could only check the catalogue <b>by hand</b>: it left the comment <i>"Verified by hand
/// instead — IdentitySeeder.cs:56 creates admin:audit:read"</i> where an assertion belonged, and honestly
/// renamed its test from <c>ThePermissionItGatesOn_Exists</c> to <c>…_IsPinned</c> rather than leave the
/// overclaim standing. <b>A guard whose coverage is decided by an assembly attribute silently stops covering
/// new code, and nothing fails when it does.</b>
/// </para>
///
/// <para>
/// <b>WHAT THIS GUARD ACTUALLY WALKS, and its one blind spot, stated plainly.</b> It finds string constants
/// and static string fields in the API assembly <b>whose member name contains "Permission"</b>, which is the
/// convention every such constant here follows, and asserts each value is in the catalogue. It does
/// <i>not</i> sweep every string literal in the assembly looking for colon-shaped values: that would flag
/// cache keys, media types and claim URIs as broken permissions, and a guard that cries wolf gets deleted.
/// So a permission code stored in a constant named something else passes unseen.
/// <see cref="TheGuardHasSomethingToCheck"/> keeps that narrowness from becoming emptiness — a narrower
/// guard that names its blind spot is worth more than none, and far more than one claiming coverage it does
/// not have.
/// </para>
/// </summary>
public sealed class ApiPermissionConstantSeedingTests
{
    private static HashSet<string> SeededCodes() =>
        IdentitySeeder.PermissionCatalog.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

    // ---- the assertion HIS-203 could not make ---------------------------------------------------------

    [Fact]
    public void TheHangfireDashboardPermission_ExistsInTheSeededCatalogue()
    {
        // The whole point of the task: an assertion where a hand-verified comment used to be. A filter
        // naming a code no row creates is the HIS-202 defect one layer down -- it would refuse everybody
        // and look like a working policy.
        Assert.Contains(HangfireDashboardAuthorizationFilter.RequiredPermission, SeededCodes());
    }

    // ---- and the general form, so the next constant is covered without anyone remembering ------------

    [Fact]
    public void EveryPermissionConstantInTheApiAssembly_IsCreatedBySeeder()
    {
        var seeded = SeededCodes();

        var unseeded = ApiPermissionConstants()
            .Where(constant => !seeded.Contains(constant.Value))
            .Select(constant => $"{constant.Value} (declared by {constant.Member})")
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unseeded.Count == 0,
            "These permission codes are declared in GreenLand.API but created by no seed row, so they can be "
            + "granted to nobody and everything gated on them is refused for every user. Add them to "
            + $"IdentitySeeder's catalogue, or name a code that exists:{Environment.NewLine}  "
            + string.Join(Environment.NewLine + "  ", unseeded));
    }

    [Fact]
    public void NoPermissionConstantInTheApiAssembly_IsBlank()
    {
        // A blank would satisfy the test above only if the catalogue happened to contain one, and would
        // otherwise gate something on a string nobody can hold.
        var blank = ApiPermissionConstants()
            .Where(constant => string.IsNullOrWhiteSpace(constant.Value))
            .Select(constant => constant.Member)
            .ToList();

        Assert.True(blank.Count == 0, "These permission constants are blank: " + string.Join(", ", blank));
    }

    [Fact]
    public void TheGuardHasSomethingToCheck()
    {
        // Asserted rather than assumed, the shape DemandedPermissionCodeSeedingTests established: if the
        // reflection stopped matching, the tests above would pass vacuously and go on passing forever.
        Assert.NotEmpty(ApiPermissionConstants());
        Assert.True(SeededCodes().Count > 500, "The seeded catalogue has probably moved.");
    }

    /// <summary>
    /// Permission codes declared as constants or static fields in the API assembly, found by member name.
    /// Instance members are deliberately excluded: those belong to requests, and HIS-202's guard already
    /// reads them off an instance in the Application assembly.
    /// </summary>
    private static List<(string Value, string Member)> ApiPermissionConstants()
    {
        var found = new List<(string, string)>();

        foreach (var type in typeof(HangfireDashboardAuthorizationFilter).Assembly.GetTypes())
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (field.FieldType != typeof(string))
                    continue;

                if (!field.Name.Contains("Permission", StringComparison.OrdinalIgnoreCase))
                    continue;

                // A const is read through GetRawConstantValue; a static readonly through GetValue(null).
                var value = field.IsLiteral ? field.GetRawConstantValue() as string : field.GetValue(null) as string;

                found.Add((value ?? string.Empty, $"{type.FullName}.{field.Name}"));
            }
        }

        return found;
    }
}
