using GreenLand.Application.Common.Messaging;
using GreenLand.Persistence.Seed;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Every permission a request demands has to be a permission the seeder creates (HIS-202).
///
/// <para>
/// <b>The defect this would have caught at the moment it was typed.</b>
/// <c>GetPharmacyStatusForPatientQuery</c> demanded <c>emr:medication-orders:read</c>. No seed row has ever
/// created that code, and <c>AuthorizationBehavior</c> has no bypass and no administrator exception — so
/// the permission could be granted to nobody, and **every call to that query was refused for every user**.
/// Administrator does not rescue it either: it receives every permission the catalogue creates, and this
/// one was never in the catalogue.
/// </para>
///
/// <para>
/// <b>Why this shape.</b> It is <c>PermissionCoverageTests</c> next door turned the other way round: that
/// one asserts every request declares <i>how</i> it is authorized, this one asserts the code it names can
/// actually exist. Both derive their subject by reflection over the Application assembly rather than from a
/// hand-kept list, for the reason <c>PharmacyRoleModelTests</c> states — a guard whose expected list is
/// typed in by hand rots the same way the thing it guards does.
/// </para>
///
/// <para>
/// <b>What it deliberately does not check:</b> whether a role grants the code. That is the other direction,
/// it is module-specific (<c>PharmacyRoleModelTests</c> and <c>InventoryRoleModelTests</c> own it for their
/// modules), and a seeded-but-ungranted code is still reachable by Administrator, so it is a policy
/// question rather than a broken endpoint.
/// </para>
/// </summary>
public sealed class DemandedPermissionCodeSeedingTests
{
    [Fact]
    public void EveryDemandedPermissionCode_IsCreatedBySeeder()
    {
        var seeded = IdentitySeeder.PermissionCatalog.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

        var unseeded = DemandedPermissionCodes()
            .Where(demanded => !seeded.Contains(demanded.Code))
            .Select(demanded => $"{demanded.Code} (demanded by {demanded.RequestName})")
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unseeded.Count == 0,
            "These permission codes are demanded by a request but created by no seed row, so they can be "
            + "granted to nobody and every call is refused for every user. Add them to IdentitySeeder's "
            + $"catalogue, or demand a code that exists:{Environment.NewLine}  "
            + string.Join(Environment.NewLine + "  ", unseeded));
    }

    [Fact]
    public void TheGuardHasSomethingToCheck()
    {
        // Asserted rather than assumed: if the reflection stopped matching, the test above would pass
        // vacuously and go on passing forever.
        Assert.True(DemandedPermissionCodes().Count > 500, "The permission-code sweep has probably stopped matching.");
        Assert.True(IdentitySeeder.PermissionCatalog.Count() > 500, "The seeded catalogue has probably moved.");
    }

    [Fact]
    public void NoRequestDemandsAnEmptyPermissionCode()
    {
        // A blank code would satisfy the test above only if the seeder happened to contain one, and would
        // otherwise be a request that is authorized by a string nobody can hold.
        var blank = DemandedPermissionCodes()
            .Where(demanded => string.IsNullOrWhiteSpace(demanded.Code))
            .Select(demanded => demanded.RequestName)
            .ToList();

        Assert.True(blank.Count == 0, "These requests demand a blank permission code: " + string.Join(", ", blank));
    }

    /// <summary>
    /// The code each permissioned request demands, read off an instance of it.
    ///
    /// <para>
    /// <c>PermissionCode</c> is an ordinary instance property, and most of these requests are records with
    /// no parameterless constructor, so each is built uninitialized rather than constructed. That is safe
    /// for the property's shape here — every implementation in this codebase returns a literal or an
    /// expression over constants — and a request whose code depended on its own arguments would show up as
    /// a blank, which the test above refuses.
    /// </para>
    /// </summary>
    private static List<(string Code, string RequestName)> DemandedPermissionCodes()
    {
        var demanded = new List<(string, string)>();

        foreach (var type in typeof(IRequirePermission).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false })
                     .Where(t => typeof(IRequirePermission).IsAssignableFrom(t))
                     .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
        {
            var instance = (IRequirePermission)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            demanded.Add((instance.PermissionCode, type.FullName ?? type.Name));
        }

        return demanded;
    }
}
