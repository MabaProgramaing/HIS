using GreenLand.Application.Features.Inventory.ItemTags.Queries.ListItemTags;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemTags;

public class ListItemTagsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListItemTagsQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ByDefault_ExcludesInactiveTags()
    {
        var active = ItemTag.Create("Active Tag");
        var inactive = ItemTag.Create("Inactive Tag");
        inactive.Deactivate();

        _fixture.DbContext.ItemTags.AddRange(active, inactive);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListItemTagsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Active Tag", result.Value[0].Name);
    }

    [Fact]
    public async Task Handle_IncludeInactiveTrue_ReturnsBoth()
    {
        var active = ItemTag.Create("Active Tag");
        var inactive = ItemTag.Create("Inactive Tag");
        inactive.Deactivate();

        _fixture.DbContext.ItemTags.AddRange(active, inactive);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListItemTagsQuery(IncludeInactive: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public async Task Handle_WithSearch_FiltersByNameSubstring()
    {
        var chain = ItemTag.Create("Cold Chain");
        var other = ItemTag.Create("High Value");

        _fixture.DbContext.ItemTags.AddRange(chain, other);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListItemTagsQuery(Search: "Cold"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("Cold Chain", result.Value[0].Name);
    }

    [Fact]
    public async Task Handle_ProjectsArabicName()
    {
        _fixture.DbContext.ItemTags.Add(ItemTag.Create("Cold Chain", "سلسلة التبريد"));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListItemTagsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("سلسلة التبريد", result.Value[0].ArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
