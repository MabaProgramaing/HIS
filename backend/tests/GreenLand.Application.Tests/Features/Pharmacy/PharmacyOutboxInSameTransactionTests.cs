using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using GreenLand.Persistence.Integration;
using GreenLand.Persistence.Interceptors;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-059: a pharmacy integration event's outbox row is written in the same SaveChanges as the
/// aggregate that raised it -- the guarantee inventory has had since HIS-049, now through one
/// shared interceptor and one publisher with a module table each. The charge Billing consumes and
/// the recall follow-up the wards are told about are exactly the rows a crash between commit and
/// handler used to lose.
///
/// Wired the way production wires it: the outbox interceptor before the dispatch interceptor,
/// MediatR publishing to the real pharmacy <c>*ToOutboxHandler</c>s.
/// </summary>
public sealed class PharmacyOutboxInSameTransactionTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;
    private readonly SaveCounter _saves = new();

    private readonly Guid _facilityId;
    private readonly Guid _locationId;
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _orderId;
    private readonly Guid _pharmacistId;
    private readonly Guid _dispenseLineId;
    private readonly Guid _lotId;
    private readonly Guid _recallId;

    public PharmacyOutboxInSameTransactionTests()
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
        services.AddSingleton<IIntegrationEnvelopeSource, PharmacyEnvelopeSource>();
        services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();
        services.AddScoped<OutboxSavingChangesInterceptor>();
        services.AddScoped<DispatchDomainEventsInterceptor>();
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseSqlite(_connection)
            // The production roster (HIS-228), from this container. The counter is appended last: it records
            // what the outbox interceptor staged.
            .AddInterceptors(InterceptorRoster.Production(sp).And(_saves)));
        AddOutboxHandlers(services);

        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "ALPHA", "Alpha Hospital", FacilityType.Hospital);
        db.AddRange(organization, facility);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.AddRange(pharmacist, patient);
        db.SaveChanges();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Medication review", "Main", DateTimeOffset.UtcNow, providerId: pharmacist.Id);
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store", facilityId: facility.Id);
        db.AddRange(encounter, warehouse);
        db.SaveChanges();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        db.Add(location);
        db.SaveChanges();

        var catalogs = PharmacyTestData.SeedCatalogsAsync(db).GetAwaiter().GetResult();
        var item = PharmacyTestData.SeedDrugItemAsync(db).GetAwaiter().GetResult();
        db.SaveChanges();

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.AddRange(lot, medicationOrder);
        db.SaveChanges();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow, requestedQuantity: 30m);
        order.AssignToLocation(location.Id);
        db.Add(order);

        // A dispense line already on the shelf, for the recall follow-up to trace back to the location.
        var earlier = Dispense.Create("DISP-2026-000000", order.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id);
        db.Add(earlier);
        db.SaveChanges();
        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        db.AddRange(concept, product);
        db.SaveChanges();
        var line = DispenseLine.Create(earlier.Id, concept.Id, product.Id, item.Id, 10m, lot.Id);

        // HIS-228: the whole 10 from the one lot. This line named a lot and allocated nothing, which
        // DispenseLineAllocationGuardInterceptor refuses outright -- the fixture only ever saved it because
        // it ran without that guard. A single lot is one share.
        line.AllocateLots([new LotShare(lot.Id, 10m, 1, "LOT-A", new DateOnly(2027, 1, 31))]);
        db.Add(line);

        var recall = ProductRecall.Create(_ => "REC-1", item.Id, RecallSource.Supplier, RecallClassification.ClassII, "Contamination", DateTimeOffset.UtcNow);
        db.Add(recall);
        db.SaveChanges();

        _facilityId = facility.Id;
        _locationId = location.Id;
        _patientId = patient.Id;
        _encounterId = encounter.Id;
        _orderId = order.Id;
        _pharmacistId = pharmacist.Id;
        _dispenseLineId = line.Id;
        _lotId = lot.Id;
        _recallId = recall.Id;

        db.ChangeTracker.Clear();
        _saves.Reset();
    }

    /// <summary>MediatR with only the pharmacy outbox handlers, so the whole engine is not needed.</summary>
    private static void AddOutboxHandlers(IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(PharmacyOutboxInSameTransactionTests).Assembly));

        var handlers = typeof(DispenseFinalizedToOutboxHandler).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(DispenseFinalizedToOutboxHandler).Namespace && t.Name.EndsWith("ToOutboxHandler", StringComparison.Ordinal));

        foreach (var handler in handlers)
        {
            foreach (var contract in handler.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>)))
            {
                services.AddTransient(contract, handler);
            }
        }
    }

    private Dispense FinalizedDispense(string number)
    {
        var dispense = Dispense.Create(number, _orderId, _patientId, _encounterId, _locationId, _pharmacistId);
        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);
        return dispense;
    }

    [Fact]
    public async Task ADispenseFinalized_ItsOutboxRowGoesInTheSameSaveChangesAsTheDispense()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var dispense = FinalizedDispense("DISP-2026-000001");
        db.Dispenses.Add(dispense);

        await db.SaveChangesAsync();

        // The first save carried both the dispense and its outbox row: the row was already Added when
        // the statements were built, not appended by a handler afterwards.
        Assert.Contains(_saves.Batches, batch => batch.Contains(typeof(Dispense)) && batch.Contains(typeof(OutboxMessage)));

        db.ChangeTracker.Clear();
        var row = await db.OutboxMessages.SingleAsync();
        Assert.Equal(PharmacyEventTypes.DispenseFinalized, row.EventType);
        Assert.Equal(dispense.Id, row.AggregateId);
        Assert.Contains("DISP-2026-000001", row.Payload);
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
    }

    [Fact]
    public async Task ARecallFollowUpCreated_ItsRowIsStagedWithTheAggregate_AndGetsItsFacilityAfterTheCommit()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var followUp = RecallFollowUp.ForDispenseLine(_recallId, _lotId, _dispenseLineId, 10m, _patientId);
        db.RecallFollowUps.Add(followUp);

        await db.SaveChangesAsync();

        Assert.Contains(_saves.Batches, batch => batch.Contains(typeof(RecallFollowUp)) && batch.Contains(typeof(OutboxMessage)));

        db.ChangeTracker.Clear();
        var row = await db.OutboxMessages.SingleAsync();
        Assert.Equal(PharmacyEventTypes.RecallFollowUpCreated, row.EventType);
        Assert.Equal(followUp.Id, row.AggregateId);
        // The facility is a lookup away (line -> dispense -> location -> warehouse); the interceptor
        // stages without it and the post-commit publisher writes it onto the row.
        Assert.Equal(_facilityId, row.FacilityId);
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
    }

    [Fact]
    public async Task ARolledBackTransaction_LeavesNoOutboxRow()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Dispenses.Add(FinalizedDispense("DISP-2026-000002"));
            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        db.ChangeTracker.Clear();
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.DoesNotContain(await db.Dispenses.ToListAsync(), d => d.Number == "DISP-2026-000002");
    }

    [Fact]
    public async Task ThePostCommitHandler_DoesNotWriteASecondRow()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.Dispenses.Add(FinalizedDispense("DISP-2026-000003"));
        await db.SaveChangesAsync();

        // The audit behaviour, or anything else, saving again later must not flush a duplicate.
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var rows = await db.OutboxMessages.ToListAsync();
        Assert.Single(rows);
        Assert.Equal(OutboxMessageStatus.Published, rows[0].Status);
    }

    [Fact]
    public void EveryPharmacyOutboxHandler_HasItsEnvelopeInTheSharedTable_AndViceVersa()
    {
        var handled = typeof(DispenseFinalizedToOutboxHandler).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("ToOutboxHandler", StringComparison.Ordinal) && t.Namespace == typeof(DispenseFinalizedToOutboxHandler).Namespace)
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>))
            .Select(i => i.GetGenericArguments()[0].GetGenericArguments()[0])
            .ToHashSet();

        Assert.Equal(handled.OrderBy(t => t.Name), PharmacyIntegrationEnvelopes.MappedEventTypes.OrderBy(t => t.Name));

        // Sixteen since HIS-120 added FirstDoseOverdue. The number is asserted as well as the set
        // because the set comparison alone passes when a handler and its envelope are BOTH missing.
        Assert.Equal(16, handled.Count);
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

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Record(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Record(eventData.Context);
            return base.SavingChanges(eventData, result);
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
