using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Roles;

/// <summary>
/// The Administrator role previously excluded payroll/occupational-health/employee-relations/credentialing
/// permissions (spec §33.1/§33.2 segregation of duties). Reverted to unrestricted at the user's explicit
/// request (2026-08-29) so their own local Administrator account has full access for exploration --
/// <see cref="IdentitySeeder.SeedAsync"/>'s own remarks on <c>RestrictedFromAdministratorPermissionPrefixes</c>
/// record the reference list a real deployment could repopulate to reinstate the separation.
/// </summary>
public sealed class IdentitySeederAdministratorPermissionsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private Task SeedAsync() => IdentitySeeder.SeedAsync(
        _fixture.DbContext, new FakePasswordHasher(), new ConfigurationBuilder().Build(),
        NullLogger.Instance, CancellationToken.None);

    private Role GetAdministrator() =>
        _fixture.DbContext.Roles.Include(r => r.Permissions).Single(r => r.Name == "Administrator");

    [Fact]
    public async Task Administrator_GetsEveryPermissionInTheCatalog()
    {
        await SeedAsync();

        var administrator = GetAdministrator();
        var allPermissionCodes = _fixture.DbContext.Permissions.Select(p => p.Code).ToHashSet();
        var grantedCodes = administrator.Permissions.Select(p => p.Code).ToHashSet();

        Assert.Equal(allPermissionCodes, grantedCodes);
    }

    [Fact]
    public async Task Administrator_GetsThePreviouslyRestrictedCategories()
    {
        await SeedAsync();

        var administrator = GetAdministrator();
        var grantedCodes = administrator.Permissions.Select(p => p.Code).ToHashSet();

        Assert.Contains("hr:payroll-runs:write", grantedCodes);
        Assert.Contains("hr:occupational-health:write", grantedCodes);
        Assert.Contains("hr:disciplinary:write", grantedCodes);
        Assert.Contains("hr:credentials:write", grantedCodes);
        Assert.Contains("hr:privileges:write", grantedCodes);
        Assert.Contains("hr:reports:sensitive:read", grantedCodes);
    }

    [Fact]
    public async Task Administrator_StillGetsEverythingOutsideThePreviouslyRestrictedCategories()
    {
        await SeedAsync();

        var administrator = GetAdministrator();
        var grantedCodes = administrator.Permissions.Select(p => p.Code).ToHashSet();

        Assert.Contains("admin:users:create", grantedCodes);
        Assert.Contains("module:hr", grantedCodes);
        Assert.Contains("hr:employees:read", grantedCodes);
        Assert.Contains("hr:employees:write", grantedCodes);
        Assert.Contains("hr:org-units:write", grantedCodes);
        Assert.Contains("hr:requisitions:write", grantedCodes);
        Assert.Contains("hr:leave-requests:write", grantedCodes);
        Assert.Contains("workflow:definitions:manage", grantedCodes);
    }

    [Fact]
    public async Task Administrator_SeededUnderTheOldRestriction_GetsThoseCodesBackOnNextSeed()
    {
        // Simulates a database seeded while the restriction was still in effect: Administrator is missing a
        // previously-restricted permission. Re-running the (idempotent, every-startup) seeder must actually
        // grant it, not just leave existing grants alone.
        await SeedAsync();
        var administrator = GetAdministrator();
        var payrollPermission = _fixture.DbContext.Permissions.Single(p => p.Code == "hr:payroll-runs:write");
        administrator.RemovePermission(payrollPermission.Id);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.DoesNotContain(_fixture.DbContext.Roles.Include(r => r.Permissions).Single(r => r.Name == "Administrator").Permissions,
            p => p.Code == "hr:payroll-runs:write");

        await SeedAsync();

        var reseeded = GetAdministrator();
        Assert.Contains(reseeded.Permissions, p => p.Code == "hr:payroll-runs:write");
    }

    public void Dispose() => _fixture.Dispose();
}
