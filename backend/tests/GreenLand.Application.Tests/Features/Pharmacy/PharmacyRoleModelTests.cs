using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The pharmacy role model (HIS-058), mirroring <c>InventoryRoleModelTests</c>. Before this the
/// forty-odd <c>pharmacy:*</c> permissions reached nobody but Administrator, and nothing asserted
/// that they had to. These tests are that assertion, plus the separation the plan asks for:
/// nobody checks their own work.
/// </summary>
public class PharmacyRoleModelTests
{
    private static readonly string[] PharmacyRoleNames =
        ["Pharmacist", "Pharmacy Technician", "Pharmacy Manager", "Infection Control"];

    private static IEnumerable<(string Name, string[] Codes)> PharmacyRoles =>
        IdentitySeeder.BaselineRoles
            .Where(r => r.PermissionCodes.Contains("module:pharmacy", StringComparer.Ordinal))
            .Select(r => (r.Name, r.PermissionCodes));

    [Fact]
    public void TheFourRoles_AreSeeded()
    {
        var names = PharmacyRoles.Select(r => r.Name).ToList();

        Assert.Equal(PharmacyRoleNames.OrderBy(n => n), names.OrderBy(n => n));
    }

    [Fact]
    public void EveryPharmacyPermission_IsGrantedToARole_OrExplicitlyUnassigned()
    {
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(r => r.PermissionCodes)
            .Where(c => c.StartsWith("pharmacy:", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var excused = IdentitySeeder.IntentionallyUnassignedPharmacyPermissions.ToHashSet(StringComparer.Ordinal);

        var orphaned = IdentitySeeder.PharmacyPermissions
            .Select(p => p.Code)
            .Where(code => !granted.Contains(code) && !excused.Contains(code))
            .ToList();

        Assert.True(
            orphaned.Count == 0,
            "Pharmacy permissions that no baseline role grants. Either add them to a role in IdentitySeeder.BaselineRoles "
            + "or add them to IdentitySeeder.IntentionallyUnassignedPharmacyPermissions with a comment "
            + $"saying why:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", orphaned)}");
    }

    [Fact]
    public void IntentionallyUnassignedList_ContainsNoCodeThatIsActuallyGranted()
    {
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(r => r.PermissionCodes)
            .ToHashSet(StringComparer.Ordinal);

        var contradictory = IdentitySeeder.IntentionallyUnassignedPharmacyPermissions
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
        var catalog = IdentitySeeder.PharmacyPermissions.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

        var unknown = IdentitySeeder.IntentionallyUnassignedPharmacyPermissions
            .Where(code => !catalog.Contains(code))
            .ToList();

        Assert.True(unknown.Count == 0, "Not in the pharmacy permission catalog: " + string.Join(", ", unknown));
    }

    [Fact]
    public void EveryPharmacyRole_ReferencesOnlyRealPermissions()
    {
        var catalog = IdentitySeeder.PharmacyPermissions.Select(p => p.Code)
            .Concat(IdentitySeeder.InventoryPermissions.Select(p => p.Code))
            .Concat(["module:pharmacy", "module:inventory"])
            .ToHashSet(StringComparer.Ordinal);

        var unknown = PharmacyRoles
            .SelectMany(r => r.Codes.Select(code => (r.Name, code)))
            .Where(x => !catalog.Contains(x.code))
            .ToList();

        // A code the seeder cannot find is silently skipped at seed time, so a typo here would be a
        // permission a role looks like it has and does not.
        Assert.True(
            unknown.Count == 0,
            "Pharmacy roles naming permissions that do not exist: "
            + string.Join(", ", unknown.Select(x => $"{x.Name} -> {x.code}")));
    }

    /// <summary>
    /// The phase-4/6 rule, encoded: whoever performs an act is not the one who checks it. A
    /// technician compounds and a pharmacist releases; a pharmacist counts and a manager
    /// investigates the variance; the pharmacist who verifies is not the technician who fills.
    /// </summary>
    [Theory]
    [InlineData("pharmacy:compounding:prepare", "pharmacy:compounding:release")]
    [InlineData("pharmacy:controlled:reconcile", "pharmacy:controlled:investigate")]
    [InlineData("pharmacy:compounding:author", "pharmacy:compounding:release")]
    public void NoRole_HoldsBothHalvesOfASegregationPair(string perform, string check)
    {
        var offenders = PharmacyRoles
            .Where(r => r.Codes.Contains(perform, StringComparer.Ordinal) && r.Codes.Contains(check, StringComparer.Ordinal))
            .Select(r => r.Name)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"{string.Join(", ", offenders)} holds both '{perform}' and '{check}'. Someone who can do the act and "
            + "sign off the same act is not a double check -- split the second half onto the checking role.");
    }

    [Fact]
    public void OnlyThePharmacist_VerifiesAndFinalizes_AndTheTechnicianDoesNeither()
    {
        var roles = PharmacyRoles.ToDictionary(r => r.Name, r => r.Codes.ToHashSet(StringComparer.Ordinal));

        Assert.Contains("pharmacy:verification:perform", roles["Pharmacist"]);
        Assert.Contains("pharmacy:dispensing:dispense", roles["Pharmacist"]);

        // The technician prepares and hands over; the check on that work is the pharmacist's.
        Assert.DoesNotContain("pharmacy:verification:perform", roles["Pharmacy Technician"]);
        Assert.DoesNotContain("pharmacy:dispensing:dispense", roles["Pharmacy Technician"]);
        Assert.DoesNotContain("pharmacy:compounding:release", roles["Pharmacy Technician"]);
        Assert.Contains("pharmacy:dispensing:deliver", roles["Pharmacy Technician"]);
        Assert.Contains("pharmacy:compounding:prepare", roles["Pharmacy Technician"]);

        // Governance never verifies or dispenses: the manager is not a second pharmacist.
        Assert.DoesNotContain("pharmacy:verification:perform", roles["Pharmacy Manager"]);
        Assert.DoesNotContain("pharmacy:dispensing:dispense", roles["Pharmacy Manager"]);
        Assert.Contains("pharmacy:formulary:govern", roles["Pharmacy Manager"]);

        // Stewardship only watches.
        Assert.All(roles["Infection Control"], code => Assert.True(
            code.EndsWith(":read", StringComparison.Ordinal) || code == "module:pharmacy",
            $"Infection Control holds a non-read permission: {code}"));
    }

    [Fact]
    public void PharmacyRoles_GrantNothingOutsideTheirModule_ExceptTheListedAllowance()
    {
        var allowance = IdentitySeeder.PharmacyRoleCrossModuleAllowance.ToHashSet(StringComparer.Ordinal);

        var strays = PharmacyRoles
            .SelectMany(r => r.Codes.Select(code => (r.Name, code)))
            .Where(x => !x.code.StartsWith("pharmacy:", StringComparison.Ordinal)
                        && x.code != "module:pharmacy"
                        && !allowance.Contains(x.code))
            .ToList();

        Assert.True(
            strays.Count == 0,
            "Pharmacy roles carrying permissions outside the module and outside the allowance: "
            + string.Join(", ", strays.Select(x => $"{x.Name} -> {x.code}")));
    }

    [Fact]
    public async Task Seeding_Twice_IsIdempotent_AndLeavesACustomRoleAlone()
    {
        using var fixture = new SqliteInMemoryFixture();

        Task SeedAsync() => IdentitySeeder.SeedAsync(
            fixture.DbContext, new FakePasswordHasher(), new ConfigurationBuilder().Build(),
            NullLogger.Instance, CancellationToken.None);

        await SeedAsync();

        // A hospital's own role, created after the first boot, with a permission the seed never grants.
        var custom = Domain.Entities.Shared.Role.Create("Night Pharmacist", "Site-defined.");
        custom.AddPermission(fixture.DbContext.Permissions.Single(p => p.Code == "pharmacy:dispense:reverse"));
        fixture.DbContext.Roles.Add(custom);
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();

        await SeedAsync();
        fixture.DbContext.ChangeTracker.Clear();

        var roles = await fixture.DbContext.Roles.Include(r => r.Permissions).ToListAsync();

        foreach (var name in PharmacyRoleNames)
        {
            var seeded = Assert.Single(roles, r => r.Name == name);
            var expected = IdentitySeeder.BaselineRoles.Single(r => r.Name == name).PermissionCodes
                .OrderBy(c => c, StringComparer.Ordinal).ToList();
            var actual = seeded.Permissions.Select(p => p.Code).OrderBy(c => c, StringComparer.Ordinal).ToList();

            Assert.Equal(expected, actual);
        }

        var night = Assert.Single(roles, r => r.Name == "Night Pharmacist");
        Assert.Equal(["pharmacy:dispense:reverse"], night.Permissions.Select(p => p.Code).ToList());
    }
}
