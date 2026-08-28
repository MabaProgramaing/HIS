using GreenLand.Application.Features.Emr.OrderSets.Commands;
using GreenLand.Application.Features.Emr.OrderSets.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.OrderSets;

/// <summary>
/// An order set is versioned so that what a clinician ordered from stays reconstructable
/// (spec §58): publishing freezes a version, revising copies it forward, and publishing the
/// revision retires the version it replaced so only one is ever live.
/// </summary>
public class OrderSetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser;
    private readonly MutableDateTimeProvider _clock = new(DateTimeOffset.UtcNow);

    public OrderSetLifecycleTests()
    {
        var author = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(author);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser = new FakeCurrentUserService { UserId = author.Id };
    }

    [Fact]
    public async Task PublishingIsRefusedWhileTheSetHasNoOrdersInIt()
    {
        var setId = await CreateDraftAsync("Chest pain");

        var handler = new PublishOrderSetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var result = await handler.Handle(new PublishOrderSetCommand(setId), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("OrderSet.Empty", result.FirstError.Code);
    }

    [Fact]
    public async Task APublishedSetCannotBeEditedInPlace()
    {
        var setId = await CreateDraftAsync("Chest pain");
        await AddItemAsync(setId, "Troponin");
        await PublishAsync(setId);

        var handler = new AddOrderSetItemCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddOrderSetItemCommand(setId, OrderType.Laboratory, OrderPriority.Routine, OrderableName: "CBC"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("OrderSet.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task RevisingCopiesTheItemsForwardAndPublishingRetiresThePreviousVersion()
    {
        var firstVersionId = await CreateDraftAsync("Chest pain");
        await AddItemAsync(firstVersionId, "Troponin");
        await AddItemAsync(firstVersionId, "ECG");
        await PublishAsync(firstVersionId);

        var reviseHandler = new ReviseOrderSetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var revision = await reviseHandler.Handle(new ReviseOrderSetCommand(firstVersionId), CancellationToken.None);

        Assert.True(revision.IsSuccess);
        Detach();

        var getHandler = new GetOrderSetByIdQueryHandler(_fixture.DbContext);
        var draft = await getHandler.Handle(new GetOrderSetByIdQuery(revision.Value), CancellationToken.None);

        Assert.True(draft.IsSuccess);
        Assert.Equal(2, draft.Value.Version);
        Assert.Equal("Draft", draft.Value.Status);
        Assert.Equal(2, draft.Value.Items.Count);
        Assert.Equal(["ECG", "Troponin"], draft.Value.Items.Select(i => i.OrderableName).OrderBy(n => n));

        await PublishAsync(revision.Value);

        var previous = await getHandler.Handle(new GetOrderSetByIdQuery(firstVersionId), CancellationToken.None);
        Assert.Equal("Retired", previous.Value.Status);
    }

    [Fact]
    public async Task TheBedsideListShowsOnlyPublishedSets()
    {
        var publishedId = await CreateDraftAsync("Chest pain");
        await AddItemAsync(publishedId, "Troponin");
        await PublishAsync(publishedId);

        await CreateDraftAsync("Sepsis");

        var handler = new ListOrderSetsQueryHandler(_fixture.DbContext);

        var bedside = await handler.Handle(new ListOrderSetsQuery(), CancellationToken.None);
        var administration = await handler.Handle(new ListOrderSetsQuery(IncludeUnpublished: true), CancellationToken.None);

        Assert.Single(bedside.Value);
        Assert.Equal("Chest pain", bedside.Value[0].Name);
        Assert.Single(bedside.Value[0].Items);
        Assert.Equal(2, administration.Value.Count);
    }

    private async Task<Guid> CreateDraftAsync(string name)
    {
        var handler = new CreateOrderSetDraftCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(new CreateOrderSetDraftCommand(name), CancellationToken.None);
        Assert.True(result.IsSuccess);
        Detach();
        return result.Value;
    }

    // Production gives each request a fresh scoped DbContext; this fixture shares one across the
    // whole test, so tracked instances have to be released between handler calls.
    private void Detach() => _fixture.DbContext.ChangeTracker.Clear();

    private async Task AddItemAsync(Guid orderSetId, string orderableName)
    {
        var handler = new AddOrderSetItemCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddOrderSetItemCommand(orderSetId, OrderType.Laboratory, OrderPriority.Routine, OrderableName: orderableName),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Detach();
    }

    private async Task PublishAsync(Guid orderSetId)
    {
        var handler = new PublishOrderSetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var result = await handler.Handle(new PublishOrderSetCommand(orderSetId), CancellationToken.None);
        Assert.True(result.IsSuccess);
        Detach();
    }

    public void Dispose() => _fixture.Dispose();
}
