using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Roles;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that the seeded Administrator role got every permission unconditionally, contradicting spec §33.2
/// ("System administrators must not automatically gain business access to payroll/health/disciplinary
/// content merely because they administer infrastructure") and §33.1's explicit list of categories requiring
/// separation (payroll, occupational health, employee relations/investigation, credentialing).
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
    public async Task Administrator_DoesNotGetAnyRestrictedCategoryPermission()
    {
        await SeedAsync();

        var administrator = GetAdministrator();
        var restrictedPrefixes = new[]
        {
            "hr:payroll-components", "hr:payroll-runs", "hr:payslips", "hr:bank-payments", "hr:payroll-accounting",
            "hr:salary-structures", "hr:compensation", "hr:benefits", "hr:insurance", "hr:loans", "hr:expense-claims",
            "hr:facility-bank-accounts", "hr:end-of-service-policies",
            "hr:occupational-health", "hr:vaccinations", "hr:exposure-incidents",
            "hr:disciplinary", "hr:grievances",
            "hr:credentials", "hr:privileges", "hr:oppe", "hr:fppe",
        };

        var grantedRestrictedCodes = administrator.Permissions
            .Select(p => p.Code)
            .Where(code => restrictedPrefixes.Any(prefix => code.StartsWith(prefix + ":", StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(grantedRestrictedCodes);
    }

    [Fact]
    public async Task Administrator_StillGetsEverythingOutsideTheRestrictedCategories()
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
    public async Task Administrator_SeededBeforeTheRestrictionExisted_HasRestrictedPermissionsRevokedOnNextSeed()
    {
        // Simulates a database seeded before this fix: Administrator already holds a restricted-category
        // permission. Re-running the (idempotent, every-startup) seeder must actually revoke it, not just
        // stop adding new ones going forward.
        await SeedAsync();
        var administrator = GetAdministrator();
        var payrollPermission = _fixture.DbContext.Permissions.Single(p => p.Code == "hr:payroll-runs:write");
        administrator.AddPermission(payrollPermission);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Contains(_fixture.DbContext.Roles.Include(r => r.Permissions).Single(r => r.Name == "Administrator").Permissions,
            p => p.Code == "hr:payroll-runs:write");

        await SeedAsync();

        var reseeded = GetAdministrator();
        Assert.DoesNotContain(reseeded.Permissions, p => p.Code == "hr:payroll-runs:write");
    }

    public void Dispose() => _fixture.Dispose();
}
