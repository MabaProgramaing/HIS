using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reservations;
using GreenLand.Application.Features.Pharmacy.Shortages;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The projection arithmetic (spec §9; HIS-125), as pure functions.
///
/// <para>
/// The two things worth proving here are the two ways this could lie: counting supply that is not
/// coming, and calling an item nobody has used "covered".
/// </para>
/// </summary>
public class ShortageProjectionMathTests
{
    [Fact]
    public void OpenInbound_IsOrderedMinusReceived_AndNeverNegative()
    {
        // A line received in full is already on the shelf; counting it again inflates supply twice.
        Assert.Equal(0m, ShortageProjection.OpenInbound(orderedQuantity: 100m, receivedQuantity: 100m));

        // A partial receipt has a real remainder.
        Assert.Equal(40m, ShortageProjection.OpenInbound(100m, 60m));

        // ReceiptTolerancePolicy lets a receipt legitimately exceed the order. That is not negative
        // inbound; it is nothing still coming.
        Assert.Equal(0m, ShortageProjection.OpenInbound(100m, 103m));
    }

    [Fact]
    public void OnlyAnApprovedOrSentOrderCountsAsComing()
    {
        // An order nobody has approved is a wish. Counting it is how a board tells a pharmacist
        // they are covered by stock that was never ordered.
        Assert.False(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.Draft));
        Assert.False(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.Submitted));
        Assert.False(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.PendingExternalApproval));
        Assert.False(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.Cancelled));

        Assert.True(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.Approved));
        Assert.True(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.Sent));
        Assert.True(ShortageProjection.CountsAsInbound(PurchaseOrderStatus.PartiallyReceived));
    }

    [Fact]
    public void SupplyIsWhatIsThereAndComing_LessDemandThatIsNotAlreadyClaimed()
    {
        // 50 on the shelf, 30 coming, 20 of demand nobody has reserved for.
        Assert.Equal(60m, ShortageProjection.ProjectedSupply(available: 50m, openInbound: 30m, unreservedDemand: 20m));

        // Demand can exceed everything, and the answer is negative rather than clamped: a board that
        // floors at zero cannot tell "just enough" from "short by two hundred".
        Assert.Equal(-100m, ShortageProjection.ProjectedSupply(50m, 0m, 150m));
    }

    [Fact]
    public void NothingIssuedRecently_IsNotProjectable_RatherThanCovered()
    {
        // The distinction the whole grading turns on. An item nobody has used might be dead stock or
        // might be one nobody has needed yet, and "covered" promises a supply nobody has measured.
        Assert.Null(ShortageProjection.DaysUntilShortage(supply: 500m, dailyConsumption: 0m));

        Assert.Equal(
            ShortageProjectionGrade.Unknown,
            ShortageProjection.Grade(500m, null, horizonDays: 30));
    }

    [Fact]
    public void DaysUntilShortage_IsSupplyOverTheRate()
    {
        Assert.Equal(10m, ShortageProjection.DaysUntilShortage(100m, 10m));
        Assert.Equal(3.3m, ShortageProjection.DaysUntilShortage(10m, 3m));

        // Already out: zero days, not a negative number and not null.
        Assert.Equal(0m, ShortageProjection.DaysUntilShortage(0m, 10m));
        Assert.Equal(0m, ShortageProjection.DaysUntilShortage(-50m, 10m));
    }

    [Fact]
    public void TheGradesAreOrderedByHowSoonSomebodyMustAct()
    {
        Assert.Equal(ShortageProjectionGrade.AlreadyShort, ShortageProjection.Grade(0m, 0m, 30));
        Assert.Equal(ShortageProjectionGrade.AlreadyShort, ShortageProjection.Grade(-5m, 0m, 30));

        Assert.Equal(ShortageProjectionGrade.Imminent, ShortageProjection.Grade(10m, 3m, 30));
        Assert.Equal(ShortageProjectionGrade.Soon, ShortageProjection.Grade(10m, 3.1m, 30));
        Assert.Equal(ShortageProjectionGrade.Soon, ShortageProjection.Grade(10m, 30m, 30));
        Assert.Equal(ShortageProjectionGrade.Covered, ShortageProjection.Grade(10m, 30.1m, 30));
    }

    [Fact]
    public void TheProjectionGradesItself_RatherThanReusingEitherShortageSeverity()
    {
        // There are two ShortageSeverity enums with different members AND different ordinals --
        // Pharmacy's Critical = 2, the Inventory report DTO's Critical = 0 -- so the same word
        // serialises to a different number depending on which one a caller binds. This asserts the
        // collision is real, so that nobody later "simplifies" the projection onto one of them.
        Assert.Equal(2, (int)GreenLand.Domain.Entities.Pharmacy.ShortageSeverity.Critical);
        Assert.Equal(0, (int)GreenLand.Application.Features.Inventory.Reports.DTOs.ShortageSeverity.Critical);

        // And the projection's own grading shares no member name with either, so a mistaken
        // reference cannot compile into the wrong scale unnoticed.
        var projectionNames = Enum.GetNames<ShortageProjectionGrade>();

        Assert.Empty(projectionNames.Intersect(
            Enum.GetNames<GreenLand.Domain.Entities.Pharmacy.ShortageSeverity>()));

        Assert.Empty(projectionNames.Intersect(
            Enum.GetNames<GreenLand.Application.Features.Inventory.Reports.DTOs.ShortageSeverity>()));
    }
}

/// <summary>
/// The projection against a real database (spec §9; HIS-125): the two double-counts the pre-check
/// names, and a partial receipt.
/// </summary>
public class ShortageProjectionQueryTests : IDisposable
{
    // Postgres, not SQLite: the projection reads Inventory’s measured consumption rate through
    // GetStockCoverAsync, and that query does not translate on SQLite — which is why Inventory’s own
    // StockCoverQueryTests are [RequiresPostgresFact] too. Same precedent, same reason.
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));

    private ProjectedShortageQueryHandler Projection() =>
        new(_fixture.DbContext,
            new InventoryStockGateway(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator));

    [RequiresPostgresFact]
    public async Task AnOrderThatAlreadyHoldsAReservation_IsNotCountedAsDemandAsWell()
    {
        var world = await BuildAsync();

        // 100 on the shelf, one open order for 40 that already holds a hard reservation.
        await ReserveAsync(world, 40m, world.OrderId);

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        Assert.True(projected.IsSuccess, projected.IsFailure ? projected.FirstError.Message : null);

        var row = Assert.Single(projected.Value.Rows);

        // The reservation already moved 40 out of Available, so Available is 60. Counting the same
        // order's 40 as demand again would subtract it twice and report 20.
        Assert.Equal(60m, row.AvailableQuantity);
        Assert.Equal(40m, row.OpenDemandQuantity);
        Assert.Equal(0m, row.UnreservedDemandQuantity);
        Assert.Equal(60m, row.ProjectedSupply);
    }

    [RequiresPostgresFact]
    public async Task AnOrderWithNoReservation_IsCountedAsDemand_BecauseNothingHasClaimedItYet()
    {
        var world = await BuildAsync();

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(projected.Value.Rows);

        // Nothing is reserved, so the shelf still shows 100 and the 40 is a real future claim.
        Assert.Equal(100m, row.AvailableQuantity);
        Assert.Equal(40m, row.UnreservedDemandQuantity);
        Assert.Equal(60m, row.ProjectedSupply);
    }

    [RequiresPostgresFact]
    public async Task APartlyReceivedPurchaseOrder_CountsOnlyWhatHasNotLandedYet()
    {
        var world = await BuildAsync();

        // Ordered 100, received 70. Thirty is still coming; the seventy is already in the 100 on
        // the shelf and counting it again would inflate supply twice over.
        await PurchaseOrderAsync(world, ordered: 100m, received: 70m, PurchaseOrderStatus.PartiallyReceived);

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(projected.Value.Rows);

        Assert.Equal(30m, row.OpenInboundQuantity);
        Assert.Equal(90m, row.ProjectedSupply);
    }

    [RequiresPostgresFact]
    public async Task AnUnapprovedPurchaseOrder_IsNotSupply()
    {
        var world = await BuildAsync();

        await PurchaseOrderAsync(world, ordered: 500m, received: 0m, PurchaseOrderStatus.Draft);

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(projected.Value.Rows);

        // An order nobody has approved is a wish. Telling a pharmacist they are covered by it is
        // how a board earns being ignored.
        Assert.Equal(0m, row.OpenInboundQuantity);
        Assert.Equal(60m, row.ProjectedSupply);
    }

    [RequiresPostgresFact]
    public async Task WithNothingIssuedRecently_TheRowIsUnknown_RatherThanCovered()
    {
        var world = await BuildAsync();

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(projected.Value.Rows);

        // The test world posts no issues, so Inventory measures no rate. That is not a long time to
        // shortage; it is no measurement at all.
        Assert.Equal(0m, row.AverageDailyConsumption);
        Assert.Null(row.DaysUntilShortage);
        Assert.Equal(ShortageProjectionGrade.Unknown, row.Grade);
        Assert.Equal(1, projected.Value.UnknownCount);
        Assert.Contains("Not the same as covered", row.Explanation);
    }

    [RequiresPostgresFact]
    public async Task ADeclaredShortage_IsShownBesideTheProjection_NotFoldedIntoIt()
    {
        var world = await BuildAsync();
        await DeclareShortageAsync(world);

        var projected = await Projection().Handle(
            new ProjectedShortageQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(projected.Value.Rows);

        // MedicationShortage stays a governance record: the projection reports that one exists and
        // does not let it change the arithmetic.
        Assert.True(row.HasDeclaredShortage);
        Assert.Equal(60m, row.ProjectedSupply);
    }

    // ---- The world ------------------------------------------------------------------------------

    private sealed record World(
        Guid LocationId, Guid WarehouseId, Guid ItemId, Guid ConceptId, Guid ProductId, Guid OrderId, Guid UserId);

    private async Task ReserveAsync(World world, decimal quantity, Guid orderId)
    {
        var gateway = new InventoryStockGateway(
            _fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

        // Inside a transaction, the way TransactionBehavior wraps the command in production: the gateway
        // takes the inventory advisory lock, and HIS-181 made that a precondition instead of a comment.
        // This helper used to call it outside one, so the lock was released inside its own statement.
        var reserved = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var result = await gateway.ReserveAsync(
                    new StockReservationRequest(
                        // Deliberately short: the gateway builds the reservation Number as "RSV-" + this
                        // key into a varchar(32), so a long key overflows on Postgres. See the HIS-125
                        // follow-up — production’s own key is 46 characters and has never been run
                        // against Postgres.
                        world.ItemId, world.WarehouseId, quantity, orderId.ToString("N")[..20],
                        SourceReferenceId: orderId,
                        SourceReferenceType: "PharmacyOrder"),
                    ct);

                await _fixture.DbContext.SaveChangesAsync(ct);

                return result;
            },
            CancellationToken.None);

        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task PurchaseOrderAsync(World world, decimal ordered, decimal received, PurchaseOrderStatus status)
    {
        var db = _fixture.DbContext;

        var supplier = Supplier.Create("SUP-1", "Acme Pharma");
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();

        var order = PurchaseOrder.Create("PO-2026-000001", supplier.Id, world.WarehouseId);
        order.AddLine(world.ItemId, ordered, unitCost: 1m);

        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync();

        // Received quantity and status are driven straight onto the rows: this test is about what
        // the projection counts, not about replaying the receiving workflow, which has its own tests.
        var line = await db.PurchaseOrderLines.FirstAsync(l => l.PurchaseOrderId == order.Id);

        db.Entry(line).Property(nameof(PurchaseOrderLine.ReceivedQuantity)).CurrentValue = received;
        db.Entry(order).Property(nameof(PurchaseOrder.Status)).CurrentValue = status;

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private async Task DeclareShortageAsync(World world)
    {
        var db = _fixture.DbContext;

        var catalog = ClinicalCatalog.Create("reason-medication-shortage", "Shortage Reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(catalog);
        await db.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(catalog.Id, "SUPPLIER-STOPPED", "Supplier has stopped shipping");
        db.ClinicalCatalogItems.Add(reason);
        await db.SaveChangesAsync();

        db.MedicationShortages.Add(MedicationShortage.Declare(
            world.ConceptId,
            GreenLand.Domain.Entities.Pharmacy.ShortageSeverity.Limited,
            new DateOnly(2026, 6, 1),
            reason.Id,
            world.UserId,
            _clock.UtcNow));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-2), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var concept = MedicationConcept.Create("PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "PARA-P", "Panadol", item.Id, 1m);
        product.SetPreferred(true);
        db.MedicationProducts.Add(product);

        db.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, null, StockStatus.Available, 100m));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Paracetamol", "500 mg", MedicationRoute.Oral, "QDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Paracetamol 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddHours(-2), concept.Id, requestedQuantity: 40m);

        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(location.Id, warehouse.Id, item.Id, concept.Id, product.Id, order.Id, pharmacist.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
