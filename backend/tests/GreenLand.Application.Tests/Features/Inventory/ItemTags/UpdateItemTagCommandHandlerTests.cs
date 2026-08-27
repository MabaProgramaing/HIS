using GreenLand.Application.Features.Inventory.ItemTags.Commands.UpdateItemTag;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemTags;

public class UpdateItemTagCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _tagId;

    public UpdateItemTagCommandHandlerTests()
    {
        var tag = ItemTag.Create("Original Name");

        _fixture.DbContext.ItemTags.Add(tag);
        _fixture.DbContext.SaveChanges();

        _tagId = tag.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateItemTagCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesName()
    {
        var command = new UpdateItemTagCommand(_tagId, "New Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var tag = await _fixture.DbContext.ItemTags.FindAsync(_tagId);
        Assert.Equal("New Name", tag!.Name);
    }

    [Fact]
    public async Task Handle_NonExistentTag_FailsNotFound()
    {
        var command = new UpdateItemTagCommand(Guid.NewGuid(), "Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemTag.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NameTakenByAnotherTag_FailsConflict()
    {
        var other = ItemTag.Create("Other Tag");
        _fixture.DbContext.ItemTags.Add(other);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdateItemTagCommand(_tagId, "Other Tag");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemTag.NameTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UpdatesArabicName()
    {
        var tag = ItemTag.Create("Cold Chain");
        _fixture.DbContext.ItemTags.Add(tag);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new UpdateItemTagCommand(tag.Id, "Cold Chain", "سلسلة التبريد"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var updated = await _fixture.DbContext.ItemTags.FindAsync(tag.Id);
        Assert.Equal("سلسلة التبريد", updated!.ArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
