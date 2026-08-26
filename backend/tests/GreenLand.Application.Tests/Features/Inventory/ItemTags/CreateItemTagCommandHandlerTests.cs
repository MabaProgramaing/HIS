using GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Inventory.ItemTags;

public class CreateItemTagCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateItemTagCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesItemTag()
    {
        var command = new CreateItemTagCommand("Cold Chain");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var tag = await _fixture.DbContext.ItemTags.FindAsync(result.Value);
        Assert.NotNull(tag);
        Assert.Equal("Cold Chain", tag!.Name);
        Assert.True(tag.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateName_FailsConflict()
    {
        await CreateHandler().Handle(new CreateItemTagCommand("High Value"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateItemTagCommand("High Value"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemTag.NameTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
