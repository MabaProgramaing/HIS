using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;
using GreenLand.Persistence;
using GreenLand.Persistence.Integration;
using GreenLand.Persistence.Interceptors;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Integration;

/// <summary>
/// HIS-049: an inventory integration event's outbox row is written in the same SaveChanges as the
/// aggregate that raised it, so a committed inventory write cannot lose its downstream event.
///
/// The context here is wired the way production wires it -- the outbox interceptor before the
/// dispatch interceptor, MediatR publishing to the real <c>*ToOutboxHandler</c>s -- because the
/// defect lived exactly in that wiring: the handlers added the row after the aggregate's
/// SaveChanges, and nothing in the pipeline was guaranteed to save again before the commit.
/// </summary>
public sealed class InventoryOutboxInSameTransactionTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;
    private readonly SaveCounter _saves = new();

    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;

    public InventoryOutboxInSameTransactionTests()
    {
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService { UserId = Guid.CreateVersion7() });
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICorrelationContext>(new FakeCorrelationContext());
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddScoped<IOutboxStaging, OutboxStaging>();
        services.AddScoped<IDomainEventOutboxPublisher, DomainEventOutboxPublisher>();
        services.AddSingleton<IIntegrationEnvelopeSource, InventoryEnvelopeSource>();
        services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();
        services.AddScoped<OutboxSavingChangesInterceptor>();
        services.AddScoped<DispatchDomainEventsInterceptor>();
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseSqlite(_connection)
            // The production roster (HIS-228), sharing this container so the interceptors see the same
            // staging, correlation and publisher the handlers do. The counter is appended last: it records
            // what the outbox interceptor staged.
            .AddInterceptors(InterceptorRoster.Production(sp).And(_saves)));
        AddOutboxHandlers(services);

        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();

        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");
        db.AddRange(category, uom, item, warehouse, supplier);
        db.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
        _saves.Reset();
    }

    /// <summary>
    /// MediatR with only the inventory outbox handlers. Scanning the Application assembly would also
    /// register the workflow handlers that react to the same events and need the whole engine.
    /// </summary>
    private static void AddOutboxHandlers(IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(InventoryOutboxInSameTransactionTests).Assembly));

        var handlers = typeof(PurchaseOrderSubmittedToOutboxHandler).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(PurchaseOrderSubmittedToOutboxHandler).Namespace && t.Name.EndsWith("ToOutboxHandler", StringComparison.Ordinal));

        foreach (var handler in handlers)
        {
            foreach (var contract in handler.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>)))
            {
                services.AddTransient(contract, handler);
            }
        }
    }

    private static PurchaseOrder SubmittedOrder(Guid supplierId, Guid warehouseId, Guid itemId, string number)
    {
        var po = PurchaseOrder.Create(number, supplierId, warehouseId);
        po.AddLine(itemId, 5m);
        po.Submit();
        return po;
    }

    [Fact]
    public async Task TheOutboxRow_GoesToTheDatabaseInTheSameSaveChangesAsTheAggregate()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var po = SubmittedOrder(_supplierId, _warehouseId, _itemId, "PO-1");
        db.PurchaseOrders.Add(po);

        await db.SaveChangesAsync();

        // The first save carried both the order and its outbox row: the row was already Added when
        // the statements were built, not appended by a handler afterwards.
        Assert.Contains(_saves.Batches, batch => batch.Contains(typeof(PurchaseOrder)) && batch.Contains(typeof(OutboxMessage)));

        db.ChangeTracker.Clear();
        var row = await db.OutboxMessages.SingleAsync();
        Assert.Equal(InventoryEventTypes.PurchaseOrderSubmitted, row.EventType);
        Assert.Equal(po.Id, row.AggregateId);
        Assert.Contains("PO-1", row.Payload);
        // Delivered in-process by the post-commit handler and marked as such on the same row.
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
    }

    [Fact]
    public async Task ARolledBackTransaction_LeavesNoOutboxRow()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.PurchaseOrders.Add(SubmittedOrder(_supplierId, _warehouseId, _itemId, "PO-2"));
            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        db.ChangeTracker.Clear();
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Empty(await db.PurchaseOrders.ToListAsync());
    }

    [Fact]
    public async Task ThePostCommitHandler_DoesNotWriteASecondRow()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.PurchaseOrders.Add(SubmittedOrder(_supplierId, _warehouseId, _itemId, "PO-3"));
        await db.SaveChangesAsync();

        // The audit behaviour, or anything else, saving again later must not flush a duplicate.
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var rows = await db.OutboxMessages.ToListAsync();
        Assert.Single(rows);
        Assert.Equal(OutboxMessageStatus.Published, rows[0].Status);
    }

    [Fact]
    public async Task WithoutTheInterceptor_TheHandlerStillStagesARow_TheOldWay()
    {
        // A context without the outbox interceptor (tests build their own): the handler falls back
        // to IIntegrationEventPublisher, which adds the row for a later save.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService());
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICorrelationContext>(new FakeCorrelationContext());
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddScoped<IOutboxStaging, OutboxStaging>();
        services.AddScoped<IDomainEventOutboxPublisher, DomainEventOutboxPublisher>();
        services.AddSingleton<IIntegrationEnvelopeSource, InventoryEnvelopeSource>();
        services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();
        services.AddScoped<DispatchDomainEventsInterceptor>();
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseSqlite(_connection)
            // The production roster (HIS-228) MINUS the outbox interceptor, which is the entire point of
            // this test: it proves the handler still stages a row the old way, through
            // IIntegrationEventPublisher, on a context that does not have the interceptor. Excluding it here
            // is the behaviour under test, not an omission.
            .AddInterceptors(InterceptorRoster.Production(sp)
                .Without(typeof(OutboxSavingChangesInterceptor))));
        AddOutboxHandlers(services);

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.PurchaseOrders.Add(SubmittedOrder(_supplierId, _warehouseId, _itemId, "PO-4"));
        await db.SaveChangesAsync();
        Assert.Empty(await db.OutboxMessages.AsNoTracking().ToListAsync());

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Single(await db.OutboxMessages.ToListAsync());
    }

    [Fact]
    public void EveryOutboxHandler_HasItsEnvelopeInTheSharedTable_AndViceVersa()
    {
        var handled = typeof(PurchaseOrderSubmittedToOutboxHandler).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("ToOutboxHandler", StringComparison.Ordinal) && t.Namespace == typeof(PurchaseOrderSubmittedToOutboxHandler).Namespace)
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>))
            .Select(i => i.GetGenericArguments()[0].GetGenericArguments()[0])
            .ToHashSet();

        Assert.Equal(handled.OrderBy(t => t.Name), InventoryIntegrationEnvelopes.MappedEventTypes.OrderBy(t => t.Name));
        Assert.Contains(typeof(PurchaseOrderSubmittedDomainEvent), handled);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }

    /// <summary>Which entity types each SaveChanges sent to the database, in order.</summary>
    private sealed class SaveCounter : SaveChangesInterceptor
    {
        public List<HashSet<Type>> Batches { get; } = [];

        public void Reset() => Batches.Clear();

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Record(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Record(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void Record(DbContext? context)
        {
            if (context is null)
                return;

            Batches.Add(context.ChangeTracker.Entries()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(e => e.Entity.GetType())
                .ToHashSet());
        }
    }
}
