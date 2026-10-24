using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.Queries.ListRoles;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using Xunit;

namespace GreenLand.Application.Tests.Features.Shared.Roles;

/// <summary>Covers the new `DeletedFilter`/`Search` parameters (the unified table's status filter and search box) end to end against a real query filter, not a mock.</summary>
public sealed class ListRolesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task ActiveOnly_IsTheDefault_AndExcludesASoftDeletedRole()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(new ListRolesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Items, r => r.Name == "Nurse");
        Assert.DoesNotContain(result.Value.Items, r => r.Name == "Retired");
    }

    [Fact]
    public async Task DeletedOnly_ReturnsOnlyTheSoftDeletedRole()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(new ListRolesQuery(DeletedFilter: DeletedFilter.DeletedOnly), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var role = Assert.Single(result.Value.Items);
        Assert.Equal("Retired", role.Name);
        Assert.True(role.IsDeleted);
    }

    [Fact]
    public async Task All_ReturnsBothTheActiveAndTheDeletedRole()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(new ListRolesQuery(DeletedFilter: DeletedFilter.All), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
    }

    [Fact]
    public async Task Search_MatchesTheNameOrTheDescription_AndIgnoresEverythingElse()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(new ListRolesQuery(Search: "nurs"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var role = Assert.Single(result.Value.Items);
        Assert.Equal("Nurse", role.Name);
    }

    [Fact]
    public async Task NameFilter_NarrowsToTheMatchingRole_OnTopOfAnyOtherFilter()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(new ListRolesQuery(NameFilter: "Nur"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var role = Assert.Single(result.Value.Items);
        Assert.Equal("Nurse", role.Name);
    }

    [Fact]
    public async Task DescriptionFilter_NarrowsOnDescriptionAlone_NotName()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        // Case matches the seed on purpose: Contains() is case-insensitive under Postgres (production)
        // but case-sensitive under SQLite (this fixture) -- this test is about field scoping, not casing.
        var result = await Handler().Handle(new ListRolesQuery(DescriptionFilter: "Ward"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var role = Assert.Single(result.Value.Items);
        Assert.Equal("Nurse", role.Name);
    }

    [Fact]
    public async Task NameFilterAndDescriptionFilter_AreAndedTogether_NotOred()
    {
        await SeedOneActiveAndOneDeletedRoleAsync();

        var result = await Handler().Handle(
            new ListRolesQuery(NameFilter: "Nurse", DescriptionFilter: "no longer used"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    private async Task SeedOneActiveAndOneDeletedRoleAsync()
    {
        var kept = Role.Create("Nurse", "Ward nurse");
        var deleted = Role.Create("Retired", "No longer used");
        _fixture.DbContext.Roles.AddRange(kept, deleted);
        await _fixture.DbContext.SaveChangesAsync();

        deleted.IsDeleted = true;
        deleted.DeletedAt = DateTimeOffset.UtcNow;
        await _fixture.DbContext.SaveChangesAsync();
    }

    private ListRolesQueryHandler Handler() => new(_fixture.DbContext);

    public void Dispose() => _fixture.Dispose();
}
