using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Roles;

/// <summary>
/// Retiring a permission code actually removes it, and its role links, from a database that already had it
/// (HIS-222).
///
/// <para>
/// <b>Why this needs a test rather than a deletion.</b> <c>IdentitySeeder</c> only ever <i>adds</i> what is
/// missing — <c>missingPermissions</c> is a set difference against the catalogue. Dropping two entries from
/// <c>HrPermissions</c> therefore changes nothing for any database a previous startup has touched: the
/// <c>Permissions</c> rows stay, and so does every <c>RolePermissions</c> link pointing at them. The result
/// would be worse than the bug it replaced — a code granted by a role and findable in no catalogue.
/// </para>
///
/// <para>
/// <b>And the order is load-bearing.</b> The permission is the principal end of the many-to-many, so the
/// links have to go before the row does. <see cref="ReSeeding_RemovesTheRoleLinksNotJustThePermission"/> is
/// what stops that being reordered by someone tidying up.
/// </para>
/// </summary>
public sealed class IdentitySeederRetiredPermissionsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly string[] Retired = ["hr:workflows:access", "hr:workflows:manage"];

    private Task SeedAsync() => IdentitySeeder.SeedAsync(
        _fixture.DbContext, new FakePasswordHasher(), new ConfigurationBuilder().Build(),
        NullLogger.Instance, CancellationToken.None);

    /// <summary>
    /// Puts the database into the state a real one is in today: seeded before the retirement, so the two
    /// rows exist and <c>Employee</c>/<c>Manager</c> hold <c>hr:workflows:access</c> — exactly the grant
    /// this task replaced.
    /// </summary>
    private async Task<(Guid AccessId, Guid ManageId)> SeedAsTheOldVersionDidAsync()
    {
        await SeedAsync();

        var access = Permission.Create("hr:workflows:access", "Decide workflow steps assigned to you.");
        var manage = Permission.Create("hr:workflows:manage", "Configure Generic Workflow Engine definitions.");
        _fixture.DbContext.Permissions.AddRange(access, manage);
        await _fixture.DbContext.SaveChangesAsync();

        foreach (var name in new[] { "Employee", "Manager" })
        {
            var role = await _fixture.DbContext.Roles.Include(r => r.Permissions).SingleAsync(r => r.Name == name);
            role.AddPermission(access);
        }

        // And on a role of an administrator's own making, because the seeder's retirement loop must not be
        // limited to the roles it seeds: the role editor can grant any catalogue code to any role.
        var bespoke = Role.Create("Workflow Coordinator", "Assigned by an administrator, not seeded.");
        bespoke.AddPermission(access);
        bespoke.AddPermission(manage);
        _fixture.DbContext.Roles.Add(bespoke);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (access.Id, manage.Id);
    }

    private async Task<HashSet<string>> GrantedCodesAsync(string roleName)
    {
        var role = await _fixture.DbContext.Roles.AsNoTracking()
            .Include(r => r.Permissions)
            .SingleAsync(r => r.Name == roleName);

        return role.Permissions.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public async Task ReSeeding_RemovesTheRetiredPermissionsThemselves()
    {
        await SeedAsTheOldVersionDidAsync();

        // The control: they really are there before the re-seed, so a passing assertion below is the
        // retirement working rather than the setup never having taken effect.
        Assert.Equal(2, await _fixture.DbContext.Permissions.CountAsync(p => Retired.Contains(p.Code)));

        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0, await _fixture.DbContext.Permissions.CountAsync(p => Retired.Contains(p.Code)));
    }

    [Fact]
    public async Task ReSeeding_RemovesTheRoleLinksNotJustThePermission()
    {
        await SeedAsTheOldVersionDidAsync();

        Assert.Contains("hr:workflows:access", await GrantedCodesAsync("Employee"));
        Assert.Contains("hr:workflows:access", await GrantedCodesAsync("Manager"));
        Assert.Contains("hr:workflows:manage", await GrantedCodesAsync("Workflow Coordinator"));

        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Every role, including one the seeder does not own: an orphaned link is the failure mode that
        // would leave a role granting a code no catalogue lists.
        Assert.DoesNotContain("hr:workflows:access", await GrantedCodesAsync("Employee"));
        Assert.DoesNotContain("hr:workflows:access", await GrantedCodesAsync("Manager"));
        Assert.DoesNotContain("hr:workflows:access", await GrantedCodesAsync("Workflow Coordinator"));
        Assert.DoesNotContain("hr:workflows:manage", await GrantedCodesAsync("Workflow Coordinator"));
    }

    [Fact]
    public async Task ReSeeding_IsIdempotent_AndDoesNotReintroduceThem()
    {
        await SeedAsTheOldVersionDidAsync();

        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The second pass matters on its own: the codes are gone from the catalogue arrays, so nothing
        // should add them back, and the soft-delete filter must keep the removed rows invisible to the
        // existingCodes read at the top of the seeder.
        Assert.Equal(0, await _fixture.DbContext.Permissions.CountAsync(p => Retired.Contains(p.Code)));
        Assert.DoesNotContain("hr:workflows:access", await GrantedCodesAsync("Employee"));
    }

    [Fact]
    public async Task AFreshDatabase_NeverGetsTheRetiredCodesAtAll()
    {
        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0, await _fixture.DbContext.Permissions.CountAsync(p => Retired.Contains(p.Code)));
    }

    [Fact]
    public async Task TheBaselineRolesNowGrantWhatTheInboxActuallyRequires()
    {
        // The point of the whole task, asserted against the codes the handlers demand rather than against
        // the seeder's own array -- ListMyWorkflowTasks and friends are gated on these four.
        await SeedAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var roleName in new[] { "Employee", "Manager" })
        {
            var granted = await GrantedCodesAsync(roleName);

            Assert.Contains("workflow:tasks:read", granted);
            Assert.Contains("workflow:tasks:act", granted);
            Assert.Contains("workflow:delegations:manage", granted);
            Assert.Contains("workflow:notifications:read", granted);

            // And NOT the authoring or administrative codes: self-service means acting on what is assigned
            // to you, and the retired code never claimed to confer either.
            Assert.DoesNotContain("workflow:definitions:manage", granted);
            Assert.DoesNotContain("workflow:definitions:publish", granted);
            Assert.DoesNotContain("workflow:instances:cancel", granted);
            Assert.DoesNotContain("workflow:instances:start", granted);
            Assert.DoesNotContain("workflow:tasks:reassign", granted);
        }
    }

    public void Dispose() => _fixture.Dispose();
}
