using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Expiry;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;
using GreenLand.Infrastructure.Repositories;
using GreenLand.Persistence;
using GreenLand.Persistence.Integration;
using GreenLand.Persistence.Interceptors;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Expiry;

/// <summary>
/// The sweep's event actually reaches the outbox — asserted through the sweep, not around it (HIS-218).
///
/// <para>
/// <b>Why this class exists separately, and it is a correction to my own first attempt.</b>
/// <see cref="MinimumShelfLifeSweepTests"/> asserts the sweep's <i>return count</i> and the event's payload,
/// and a mutation proved that insufficient: <b>commenting out the raise left all sixteen of those tests
/// green</b>, because the counter and the payload were each observed without the sweep in the middle. Nothing
/// watched the sweep <i>produce</i> the event — which is the exact shape of the defect this whole task fixes,
/// a chain whose first link is missing while everything downstream looks fine.
/// </para>
///
/// <para>
/// The sibling <c>StockExpirySweepTests</c> has the same weakness (it raises the event itself, then asserts
/// the sweep's count separately). It was the pattern to hand, and copying it would have copied the hole.
/// </para>
///
/// <para>
/// So this wires the real chain — the sweep's own <c>SaveChangesAsync</c>, the dispatch interceptor, the
/// <c>ToOutboxHandler</c> and the staging interceptor — and asserts an <b>outbox row</b>, which is what
/// acceptance (b) asks for and what dies the moment the raise stops happening.
/// </para>
/// </summary>
public sealed class MinimumShelfLifeSweepOutboxTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 6, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly Today = new(2026, 6, 15);

    public MinimumShelfLifeSweepOutboxTests()
    {
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService { UserId = Guid.CreateVersion7() });
        services.AddSingleton<IDateTimeProvider>(_clock);
        services.AddSingleton<ICorrelationContext>(new FakeCorrelationContext());
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddScoped<IOutboxStaging, OutboxStaging>();

        // The integration event is re-raised in process as an IntegrationEventNotification, and scanning the
        // whole Application assembly means every subscriber to it is registered -- including the alerting
        // handler, which is the very consumer this chain exists to feed. Its guard is real production wiring,
        // so it is registered rather than stubbed: a test that could not resolve the alert consumer would be
        // asserting a chain one link shorter than the one it claims to prove.
        services.AddScoped<IInboxGuard, InboxGuard>();
        services.AddScoped<IDomainEventOutboxPublisher, DomainEventOutboxPublisher>();
        services.AddSingleton<IIntegrationEnvelopeSource, InventoryEnvelopeSource>();
        // A recording publisher, not InProcessIntegrationEventPublisher: the in-process one fans the
        // integration event out to every subscriber, including the alerting handler, which drags in a
        // dependency chain this test has no interest in. The outbox ROW is what acceptance (b) asks for, and
        // OutboxSavingChangesInterceptor writes it either way.
        services.AddSingleton<IIntegrationEventPublisher>(new RecordingIntegrationEventPublisher());
        services.AddScoped<OutboxSavingChangesInterceptor>();
        services.AddScoped<DispatchDomainEventsInterceptor>();
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IUnitOfWork>(sp => new UnitOfWork(sp.GetRequiredService<ApplicationDbContext>()));
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseSqlite(_connection)
            .AddInterceptors(
                sp.GetRequiredService<OutboxSavingChangesInterceptor>(),
                sp.GetRequiredService<DispatchDomainEventsInterceptor>()));

        // TWO handlers by name, not an assembly scan, and the reason is worth recording: scanning the
        // Application assembly registers every INotificationHandler<IntegrationEventNotification> -- five of
        // them (HIS-206) -- and resolving them drags in each one’s own dependency graph. Two attempts were
        // spent feeding that cascade before stopping: this test is about ONE chain, so it wires exactly that
        // chain and nothing else.
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MinimumShelfLifeSweepOutboxTests).Assembly));
        services.AddTransient<IRequestHandler<SweepMinimumShelfLifeCommand, Result<int>>, SweepMinimumShelfLifeCommandHandler>();
        services.AddTransient<INotificationHandler<DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent>>,
            MinimumShelfLifeViolationToOutboxHandler>();

        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task TheSweepItself_PutsAMinimumShelfLifeViolationOnTheOutbox()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var item = Item.Create("ITM1", "Item One", category.Id, uom.Id);
        db.Items.Add(item);
        db.PickingStrategyPolicies.Add(PickingStrategyPolicy.Create(
            PickingStrategy.Fefo, minimumShelfLifeDays: 30, blockBelowMinimumShelfLife: true));
        await db.SaveChangesAsync();

        // 29 days left against a 30-day minimum: the crossing day.
        var lot = StockLot.Create(item.Id, "LOT-OUTBOX", Today.AddDays(29));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m));
        await db.SaveChangesAsync();

        // Nothing on the outbox from the setup, so the row below is the sweep's.
        Assert.Empty(await db.OutboxMessages.AsNoTracking().ToListAsync());

        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new SweepMinimumShelfLifeCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);

        var row = Assert.Single(await db.OutboxMessages.AsNoTracking().ToListAsync());

        Assert.Equal(InventoryEventTypes.MinimumShelfLifeViolationDetected, row.EventType);
        Assert.Contains(lot.Id.ToString(), row.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ABatchAboveTheMinimum_PutsNothingOnTheOutbox()
    {
        // The control: the assertion above has to be the sweep firing, not the harness manufacturing a row.
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var category = ItemCategory.Create("CAT2", "Category 2");
        var uom = UnitOfMeasure.Create("BX", "Box");
        var warehouse = Warehouse.Create("WH2", "Warehouse Two");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var item = Item.Create("ITM2", "Item Two", category.Id, uom.Id);
        db.Items.Add(item);
        db.PickingStrategyPolicies.Add(PickingStrategyPolicy.Create(
            PickingStrategy.Fefo, minimumShelfLifeDays: 30, blockBelowMinimumShelfLife: true));
        await db.SaveChangesAsync();

        var lot = StockLot.Create(item.Id, "LOT-SAFE", Today.AddDays(90));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m));
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new SweepMinimumShelfLifeCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Empty(await db.OutboxMessages.AsNoTracking().ToListAsync());
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }
}
