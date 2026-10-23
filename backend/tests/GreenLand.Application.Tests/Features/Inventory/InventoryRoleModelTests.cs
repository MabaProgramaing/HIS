using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// Guards the inventory role model as a policy, not as a list of strings.
///
/// All 111 inventory permission codes were seeded into the catalog and granted to no baseline role
/// for the module's whole life, so every permission-gated control was invisible to everyone except
/// Administrator. Nothing failed when that happened, because nothing asserted the codes had to reach
/// anybody. These tests are that assertion.
/// </summary>
public class InventoryRoleModelTests
{
    // An inventory role is one whose home is the inventory module. A role from another module that
    // reaches into inventory on purpose -- the Pharmacy Manager holds the shared alert rules
    // (HIS-057) -- is not one, and is checked by its own module's tests.
    private static IEnumerable<(string Name, string[] Codes)> InventoryRoles =>
        IdentitySeeder.BaselineRoles
            .Where(r => r.PermissionCodes.Any(c => c.StartsWith("inventory:", StringComparison.Ordinal))
                        && !r.PermissionCodes.Any(c => c.StartsWith("module:", StringComparison.Ordinal) && c != "module:inventory"))
            .Select(r => (r.Name, r.PermissionCodes));

    [Fact]
    public void EveryInventoryPermission_IsGrantedToARole_OrExplicitlyUnassigned()
    {
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(r => r.PermissionCodes)
            .Where(c => c.StartsWith("inventory:", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var excused = IdentitySeeder.IntentionallyUnassignedInventoryPermissions.ToHashSet(StringComparer.Ordinal);

        var orphaned = IdentitySeeder.InventoryPermissions
            .Select(p => p.Code)
            .Where(code => !granted.Contains(code) && !excused.Contains(code))
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            orphaned.Count == 0,
            "These inventory permissions reach no baseline role and are not on the intentionally-unassigned "
            + "list, so nobody but Administrator can use the features they gate. Either grant them to a role "
            + "or add them to IdentitySeeder.IntentionallyUnassignedInventoryPermissions with a comment "
            + $"saying why:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", orphaned)}");
    }

    [Fact]
    public void IntentionallyUnassignedList_ContainsNoCodeThatIsActuallyGranted()
    {
        // Otherwise the list becomes a lie over time: a code gets granted to a role and stays on the
        // "deliberately nobody has this" list, and the next reader trusts the wrong one.
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(r => r.PermissionCodes)
            .ToHashSet(StringComparer.Ordinal);

        var contradictory = IdentitySeeder.IntentionallyUnassignedInventoryPermissions
            .Where(granted.Contains)
            .ToList();

        Assert.True(
            contradictory.Count == 0,
            "Listed as intentionally unassigned but actually granted to a baseline role: "
            + string.Join(", ", contradictory));
    }

    [Fact]
    public void IntentionallyUnassignedList_ReferencesOnlyRealPermissions()
    {
        var catalog = IdentitySeeder.InventoryPermissions.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

        var unknown = IdentitySeeder.IntentionallyUnassignedInventoryPermissions
            .Where(code => !catalog.Contains(code))
            .ToList();

        Assert.True(
            unknown.Count == 0,
            "On the intentionally-unassigned list but not in the permission catalog -- a typo, or a code "
            + "that was renamed and left behind: " + string.Join(", ", unknown));
    }

    /// <summary>
    /// The pairs that must not sit in one job. Raising a document and approving it are the two halves
    /// of a control; one person holding both is the shape most purchasing and stock fraud takes.
    /// </summary>
    public static TheoryData<string, string> SegregationPairs => new()
    {
        { "inventory:requisitions:write", "inventory:requisitions:approve" },
        { "inventory:contracts:write", "inventory:contracts:approve" },
        { "inventory:quotations:write", "inventory:quotations:award" },
        { "inventory:adjustments:write", "inventory:adjustments:authorize" },
        { "inventory:disposals:write", "inventory:disposals:approve" },
        { "inventory:purchase-orders:write", "inventory:purchase-orders:close" },
    };

    [Theory]
    [MemberData(nameof(SegregationPairs))]
    public void NoRole_HoldsBothHalvesOfASegregationPair(string raise, string approve)
    {
        var offenders = InventoryRoles
            .Where(r => r.Codes.Contains(raise, StringComparer.Ordinal)
                        && r.Codes.Contains(approve, StringComparer.Ordinal))
            .Select(r => r.Name)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"{string.Join(", ", offenders)} holds both '{raise}' and '{approve}'. Someone who can raise "
            + "what they approve is not segregation of duties -- split the second half onto the approving role.");
    }

    [Fact]
    public void EveryInventoryRole_CanOpenTheModule()
    {
        // A role holding inventory permissions but not module:inventory is granted nothing in practice:
        // the module route guard turns it away before any of its codes are consulted.
        var lockedOut = InventoryRoles
            .Where(r => !r.Codes.Contains("module:inventory", StringComparer.Ordinal))
            .Select(r => r.Name)
            .ToList();

        Assert.True(
            lockedOut.Count == 0,
            "Holds inventory permissions but not module:inventory, so the module guard refuses them before "
            + "any permission is checked: " + string.Join(", ", lockedOut));
    }

    [Fact]
    public void EveryInventoryRole_CanOpenTheHospitalMap()
    {
        Assert.All(InventoryRoles, role => Assert.Contains("facility:map:read", role.Codes));
    }

    [Fact]
    public void InventoryRoles_GrantNoPermissionOutsideTheirModule()
    {
        // A supply-chain job should not quietly carry HR or billing access. Catches a copy-paste from
        // the role above it, which is exactly how these lists drift.
        var strays = InventoryRoles
            .SelectMany(r => r.Codes.Select(code => (r.Name, code)))
            .Where(x => !x.code.StartsWith("inventory:", StringComparison.Ordinal)
                        && x.code != "module:inventory"
                        && !IdentitySeeder.InventoryRoleCrossModuleAllowance.Contains(x.code))
            .ToList();

        Assert.True(
            strays.Count == 0,
            "Inventory roles carrying non-inventory permissions: "
            + string.Join(", ", strays.Select(x => $"{x.Name} -> {x.code}")));
    }
}
