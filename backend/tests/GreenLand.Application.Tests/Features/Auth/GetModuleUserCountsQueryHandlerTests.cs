using GreenLand.Application.Features.Shared.Auth.Queries.GetModuleUserCounts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Auth;

/// <summary>The launcher's "N users" line: active accounts per module, each counted once however many roles grant it.</summary>
public class GetModuleUserCountsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task CountsEachActiveUserOncePerModule_AndIgnoresInactiveUsersAndNonModulePermissions()
    {
        var shell = Permission.Create("module:shell", "launcher");
        var emr = Permission.Create("module:emr", "emr");
        var lab = Permission.Create("module:lab", "lab");
        var notAModule = Permission.Create("emr:patients:read", "read patients");

        var clinician = Role.Create("Clinician", "clinician");
        clinician.AddPermission(shell);
        clinician.AddPermission(emr);
        clinician.AddPermission(notAModule);

        // A second role granting EMR again must not count its holders twice.
        var reviewer = Role.Create("Reviewer", "reviewer");
        reviewer.AddPermission(emr);
        reviewer.AddPermission(lab);

        var both = User("both");
        both.AssignRole(clinician);
        both.AssignRole(reviewer);

        var clinicianOnly = User("clinician");
        clinicianOnly.AssignRole(clinician);

        var gone = User("gone");
        gone.AssignRole(reviewer);
        gone.Deactivate();

        _fixture.DbContext.AddRange(shell, emr, lab, notAModule, clinician, reviewer, both, clinicianOnly, gone);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetModuleUserCountsQueryHandler(_fixture.DbContext)
            .Handle(new GetModuleUserCountsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [new ModuleUserCountDto("emr", 2), new ModuleUserCountDto("lab", 1), new ModuleUserCountDto("shell", 2)],
            result.Value);
    }

    [Fact]
    public void IsGatedOnTheLauncher()
    {
        Assert.Equal("module:shell", new GetModuleUserCountsQuery().PermissionCode);
    }

    private static AppUser User(string username) =>
        AppUser.Create(username, "hash", PersonName.Create("Test", username), ContactInfo.Create($"{username}@test.local"));

    public void Dispose() => _fixture.Dispose();
}
