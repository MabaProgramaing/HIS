using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Shared.AppUsers.Commands.AssignRoleToUser;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Roles;

public class AssignRoleToUserCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeAuditService _audit = new();

    private AssignRoleToUserCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _currentUser, _audit);

    private (AppUser User, Role Role) SeedUserAndRole()
    {
        var user = AppUser.Create("alice", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("alice@test.local"));
        var role = Role.Create("EMR Staff", "Access to EMR only.");

        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.Roles.Add(role);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, role);
    }

    [Fact]
    public async Task Handle_AssignsRoleAndAuditsWithSubjectAndRoleName()
    {
        var (user, role) = SeedUserAndRole();

        var result = await CreateHandler().Handle(new AssignRoleToUserCommand(user.Id, role.Name), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reloaded = await _fixture.DbContext.AppUsers.Include(u => u.Roles).SingleAsync(u => u.Id == user.Id);
        Assert.Contains(reloaded.Roles, r => r.Id == role.Id);

        Assert.Contains(_audit.Events, e =>
            e.EventType == AuditEventTypes.RoleAssigned && e.SubjectUserId == user.Id && e.Metadata!.Contains(role.Name));
    }

    [Fact]
    public async Task Handle_AssigningTheSameRoleTwice_IsIdempotentAndDoesNotDuplicateTheJoinRow()
    {
        var (user, role) = SeedUserAndRole();

        var first = await CreateHandler().Handle(new AssignRoleToUserCommand(user.Id, role.Name), CancellationToken.None);
        Assert.True(first.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        // This is the exact scenario that broke in production: EF's Update() on a detached graph
        // with an eager-loaded many-to-many collection can misfire on a second write. Assigning an
        // already-assigned role must not throw and must not create a second join row.
        var second = await CreateHandler().Handle(new AssignRoleToUserCommand(user.Id, role.Name), CancellationToken.None);
        Assert.True(second.IsSuccess);

        var reloaded = await _fixture.DbContext.AppUsers.Include(u => u.Roles).SingleAsync(u => u.Id == user.Id);
        Assert.Single(reloaded.Roles);
    }

    [Fact]
    public async Task Handle_WithNonExistentUser_ReturnsNotFound()
    {
        var role = Role.Create("Some Role", "desc");
        _fixture.DbContext.Roles.Add(role);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new AssignRoleToUserCommand(Guid.NewGuid(), role.Name), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AppUser.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithNonExistentRole_ReturnsNotFound()
    {
        var user = AppUser.Create("bob", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("bob@test.local"));
        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new AssignRoleToUserCommand(user.Id, "No Such Role"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Role.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
