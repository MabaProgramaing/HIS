using GreenLand.Application.Features.Inventory.ItemTags.Commands.SetItemTagActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemTags;

public class SetItemTagActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _tagId;

    public SetItemTagActiveCommandHandlerTests()
    {
        var tag = ItemTag.Create("Cold Chain");

        _fixture.DbContext.ItemTags.Add(tag);
        _fixture.DbContext.SaveChanges();

        _tagId = tag.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveTag_SetsIsActiveFalse()
    {
        var handler = new SetItemTagActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemTagActiveCommand(_tagId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var tag = await _fixture.DbContext.ItemTags.FindAsync(_tagId);
        Assert.False(tag!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedTag_SetsIsActiveTrue()
    {
        var handler = new SetItemTagActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetItemTagActiveCommand(_tagId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetItemTagActiveCommand(_tagId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var tag = await _fixture.DbContext.ItemTags.FindAsync(_tagId);
        Assert.True(tag!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentTag_FailsNotFound()
    {
        var handler = new SetItemTagActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemTagActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemTag.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
