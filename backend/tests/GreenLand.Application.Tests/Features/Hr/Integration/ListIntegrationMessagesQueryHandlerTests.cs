using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Hr.Integration.Queries.ListIntegrationMessages;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Application.Tests.Features.Hr.Integration;

/// <summary>
/// The Integration Hub screen (spec §137) now reads HR's events off the shared <c>OutboxMessages</c>
/// table (see <see cref="ListIntegrationMessagesQueryHandler"/>) -- a table Inventory also writes to,
/// so the handler must filter down to <see cref="IntegrationEventTypes.All"/> and must never leak an
/// Inventory row onto HR's own monitoring screen.
/// </summary>
public sealed class ListIntegrationMessagesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static OutboxMessage CreateMessage(string eventType, OutboxMessageStatus status = OutboxMessageStatus.Published) =>
        OutboxMessage.Create(
            Guid.CreateVersion7(), eventType, IntegrationEventTypes.SchemaVersion, "Employee", Guid.CreateVersion7(),
            Guid.CreateVersion7(), "{}", DateTimeOffset.UtcNow);

    [Fact]
    public async Task Handle_ExcludesNonHrOutboxRows()
    {
        var hrMessage = CreateMessage(IntegrationEventTypes.EmployeeCreated);
        var inventoryMessage = CreateMessage("Inventory.PurchaseOrder.Submitted.v1");
        _fixture.DbContext.OutboxMessages.AddRange(hrMessage, inventoryMessage);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListIntegrationMessagesQueryHandler(_fixture.DbContext)
            .Handle(new ListIntegrationMessagesQuery(null, null, null, null, null), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal(IntegrationEventTypes.EmployeeCreated, item.EventType);
        Assert.Equal("HR", item.SourceSystem);
        Assert.Equal("Identity/EMR", item.TargetSystem);
    }

    [Fact]
    public async Task Handle_FiltersByStatus()
    {
        var failed = CreateMessage(IntegrationEventTypes.PayrollFinalized, OutboxMessageStatus.Failed);
        failed.MarkFailed(DateTimeOffset.UtcNow, "boom");
        _fixture.DbContext.OutboxMessages.AddRange(failed, CreateMessage(IntegrationEventTypes.PayrollFinalized));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListIntegrationMessagesQueryHandler(_fixture.DbContext)
            .Handle(new ListIntegrationMessagesQuery(null, OutboxMessageStatus.Failed, null, null, null), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Failed", item.Status);
        Assert.Equal("boom", item.ErrorMessage);
    }

    public void Dispose() => _fixture.Dispose();
}
