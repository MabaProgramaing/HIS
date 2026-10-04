using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Domain.Events;
using GreenLand.Application.Features.Pharmacy.Stock;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-074 (spec §8.1): a verified order claims its stock when policy says so -- Inventory holds it,
/// pharmacy keeps the business reference -- the dispense converts the hold to the issue, a
/// cancelled or rejected order gives it back, the sweep releases what outlived the TTL, and the
/// availability panel says who the Reserved figure is for.
/// </summary>
public class PharmacyReservationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private PharmacyReservationService Reservations() => PharmacyTestData.Reservations(_fixture, _clock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), Reservations(),
            PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            new LotSelectionService(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock),
            Reservations(),
            PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    [Fact]
    public async Task Verify_ReservesTheRequestedQuantity_ForAControlledMedication_UnderTheBuiltInPolicy()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);

        var verified = await VerifyAsync(world);
        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.NotNull(order.StockReservationId);
        Assert.Equal(3m, order.ReservedStockQuantity);

        var hold = await Gateway().GetReservationAsync(order.StockReservationId!.Value, CancellationToken.None);
        Assert.NotNull(hold);
        Assert.Equal(ReservationStatus.Active, hold!.Status);
        Assert.Equal(world.LotId, hold.StockLotId);
        Assert.Equal(_clock.UtcNow.AddHours(24), hold.ExpiresAt);
        // This used to assert "RSV-PHARM-ORD-" + the full guid -- 46 characters against a
        // varchar(32), so the number it demanded could never have been stored by a real database.
        // SQLite accepted it happily, which is precisely how HIS-143's defect stayed invisible.
        var expected = InventoryStockGateway.ReservationNumber($"PHARM-ORD-{world.OrderId:N}");

        Assert.Equal(expected, hold.Number);
        Assert.True(hold.Number.Length <= 32, $"'{hold.Number}' would not fit the column.");
        Assert.StartsWith("RSV-PHARM-ORD-", hold.Number, StringComparison.Ordinal);

        // Three boxes moved from Available to Reserved; nothing left the building.
        Assert.Equal(2m, await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
        var reserved = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Reserved).SumAsync(b => b.QuantityOnHand);
        Assert.Equal(3m, reserved);
    }

    [Fact]
    public async Task Verify_DoesNotReserve_WhenPolicySaysNo_AndDoesNotFail_WhenStockIsShort()
    {
        var plain = await BuildWorldAsync(isControlled: false, requestedTablets: 30m, onHandBoxes: 5m);
        Assert.True((await VerifyAsync(plain)).IsSuccess);
        Assert.Null((await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == plain.OrderId)).StockReservationId);

        // A location that holds everything -- but the shelf is short: verification still signs.
        var location = await _fixture.DbContext.PharmacyLocations.SingleAsync(l => l.Id == plain.LocationId);
        location.SetReservesAllVerifiedOrders(true);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var big = await BuildOrderAsync(plain, requestedTablets: 200m);
        var verified = await VerifyAsync(big);
        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
        Assert.Null((await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == big.OrderId)).StockReservationId);

        // Within stock, the location default holds it.
        var fits = await BuildOrderAsync(plain, requestedTablets: 20m);
        Assert.True((await VerifyAsync(fits)).IsSuccess);
        Assert.NotNull((await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == fits.OrderId)).StockReservationId);
    }

    // ---- What the pharmacist is told about the hold (HIS-109) ---------------------------------
    //
    // The reservation service has always produced this outcome and verification always threw it
    // away, so a pharmacist signed an order and learned nothing about whether its stock was claimed.

    [Fact]
    public async Task Verification_TellsThePharmacistWhatTheHoldDid()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);

        var verified = await VerifyAsync(world);
        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);

        var reservation = verified.Value.Reservation;

        Assert.NotNull(reservation);
        Assert.True(reservation!.Held);
        Assert.Equal(3m, reservation.HeldStockQuantity);
        Assert.NotNull(reservation.ReservationId);

        // The reason is written for a person, not a log: it says how much and until when.
        Assert.Contains("Held 3", reservation.Reason);
    }

    /// <summary>
    /// The half that matters most: verification <b>never</b> fails for want of stock, and now says so
    /// out loud instead of silently. A pharmacist who cannot see that the hold was refused finds out
    /// at the shelf.
    /// </summary>
    [Fact]
    public async Task Verification_SaysWhyNoStockWasHeld_AndStillSigns()
    {
        var world = await BuildWorldAsync(isControlled: false, requestedTablets: 30m, onHandBoxes: 5m);

        var verified = await VerifyAsync(world);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);

        var reservation = verified.Value.Reservation;

        Assert.NotNull(reservation);
        Assert.False(reservation!.Held);
        Assert.Null(reservation.HeldStockQuantity);
        Assert.Null(reservation.ReservationId);

        // Which of the roughly ten reasons it was -- not a generic failure.
        Assert.Equal("Policy does not hold stock for this medication at this location.", reservation.Reason);

        // And the signature stands.
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, order.Status);
    }

    /// <summary>
    /// A rejected order is not a held order, and there is nothing to report about a hold that was
    /// given back rather than placed.
    /// </summary>
    [Fact]
    public async Task ARejectedVerification_ReportsNoHold()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);

        var rejected = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(
                world.OrderId, 1, VerificationOutcome.NotVerified, "Prescriber contacted; dose in doubt.", false, null),
            CancellationToken.None);

        Assert.True(rejected.IsSuccess, rejected.IsFailure ? rejected.FirstError.Message : null);
        Assert.Null(rejected.Value.Reservation);
    }

    /// <summary>
    /// An amended order re-sizes its hold (HIS-074 follow-up (b)). The mechanism is two halves that
    /// already existed and had never been proved together: intake releases the old version's hold
    /// when it supersedes it, and the new version claims its own when somebody verifies it. The
    /// point of the test is the arithmetic in between — the second hold is for the NEW quantity, and
    /// the first is actually given back rather than left occupying the shelf.
    /// </summary>
    [Fact]
    public async Task AnAmendment_GivesBackTheOldHold_AndReVerificationHoldsTheNewQuantity()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);

        // Intake re-resolves the medication from the EMR order's definition when it amends, and the
        // world links the pharmacy order to its concept directly, so the link has to exist for the
        // new version to be dispensable. Written through the entry: both setters are private.
        var definition = MedicationDefinition.Create("AMOX", "Amoxicillin");
        _fixture.DbContext.MedicationDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();

        var conceptRow = await _fixture.DbContext.MedicationConcepts.SingleAsync(c => c.Code == "AMOX-500");
        _fixture.DbContext.Entry(conceptRow).Property(nameof(MedicationConcept.MedicationDefinitionId)).CurrentValue = definition.Id;

        var clinicalRow = await _fixture.DbContext.MedicationOrders.SingleAsync(o => o.Id == world.MedicationOrderId);
        _fixture.DbContext.Entry(clinicalRow).Property(nameof(MedicationOrder.MedicationDefinitionId)).CurrentValue = definition.Id;

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await VerifyAsync(world);

        var first = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        var firstHold = first.StockReservationId!.Value;
        Assert.Equal(3m, first.ReservedStockQuantity);

        // The prescriber halves the dose. Written through the EF entry because the EMR order's
        // setters are private and an amendment is something the EMR does to it, not a pharmacy act
        // -- the same idiom PharmacyOrderVersionTests uses.
        var clinical = await _fixture.DbContext.MedicationOrders.SingleAsync(o => o.Id == world.MedicationOrderId);
        var entry = _fixture.DbContext.Entry(clinical);
        entry.Property(nameof(MedicationOrder.Dose)).CurrentValue = "15 tablets";
        entry.Property(nameof(MedicationOrder.DoseValue)).CurrentValue = 15m;
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await new MedicationOrderStatusChangedPharmacyIntakeHandler(_fixture.DbContext, _clock, Reservations(), new InboxGuard(_fixture.DbContext, _clock), new PharmacyRoutingService(_fixture.DbContext))
            .Handle(new DomainEventNotification<MedicationOrderStatusChangedDomainEvent>(
                new MedicationOrderStatusChangedDomainEvent(world.MedicationOrderId, world.PatientId, MedicationOrderStatus.Active, MedicationOrderStatus.Active)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // The superseded version let its stock go the moment it stopped being the live one.
        Assert.Equal(ReservationStatus.Released, (await Gateway().GetReservationAsync(firstHold, CancellationToken.None))!.Status);

        var amended = await _fixture.DbContext.PharmacyOrders.AsNoTracking()
            .SingleAsync(o => o.MedicationOrderId == world.MedicationOrderId && o.IsCurrentVersion);

        Assert.Equal(2, amended.OrderVersion);
        Assert.Null(amended.StockReservationId);

        var reverified = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(amended.Id, amended.OrderVersion, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(reverified.IsSuccess, reverified.IsFailure ? reverified.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var held = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == amended.Id);

        Assert.NotNull(held.StockReservationId);
        Assert.NotEqual(firstHold, held.StockReservationId!.Value);
        Assert.True(reverified.Value.Reservation!.Held);

        // The shelf is short by the new hold only: the old one is not still sitting on it.
        Assert.Equal(5m - held.ReservedStockQuantity!.Value,
            await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task Finalize_ConvertsTheHoldToTheIssue_AndARepeatedFinalizeIsANoOp()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);
        await VerifyAsync(world);
        var heldId = (await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId)).StockReservationId!.Value;

        var first = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m)], CheckedByUserId: world.CheckerId), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == first.Value);
        var issue = await _fixture.DbContext.InventoryTransactions.AsNoTracking().SingleAsync(t => t.Id == line.InventoryTransactionId);
        Assert.Equal(StockStatus.Reserved, issue.StockStatus);
        Assert.Equal(3m, issue.Quantity);
        Assert.Equal(world.LotId, issue.StockLotId);
        Assert.Equal(line.StockSourceKey, issue.ReferenceNumber);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Null(order.StockReservationId);
        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);

        Assert.Equal(2m, await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
        Assert.Equal(0m, await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Reserved).SumAsync(b => b.QuantityOnHand));

        // A duplicate convert on the same line key does nothing: the gateway hands back the issue it already posted.
        var again = await Gateway().ConvertReservationToIssueAsync(
            new ReservationIssueRequest(heldId, 3m, line.StockSourceKey), CancellationToken.None);
        Assert.True(again.IsSuccess);
        Assert.Equal(issue.Id, again.Value);
        Assert.Equal(1, await _fixture.DbContext.InventoryTransactions.AsNoTracking().CountAsync(t => t.Type == InventoryTransactionType.Issue));
    }

    [Fact]
    public async Task ADiscontinuedOrder_ReleasesItsHold()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);
        await VerifyAsync(world);
        var held = (await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId)).StockReservationId!.Value;

        // The clinical order is discontinued: intake cancels the pharmacy order and gives the stock back.
        var clinical = await _fixture.DbContext.MedicationOrders.SingleAsync(o => o.Id == world.MedicationOrderId);
        clinical.Discontinue("Course stopped");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await new MedicationOrderStatusChangedPharmacyIntakeHandler(_fixture.DbContext, _clock, Reservations(), new InboxGuard(_fixture.DbContext, _clock), new PharmacyRoutingService(_fixture.DbContext))
            .Handle(new DomainEventNotification<MedicationOrderStatusChangedDomainEvent>(
                new MedicationOrderStatusChangedDomainEvent(world.MedicationOrderId, world.PatientId, MedicationOrderStatus.Active, MedicationOrderStatus.Discontinued)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Equal(PharmacyOrderStatus.Discontinued, order.Status);
        Assert.Null(order.StockReservationId);
        Assert.Equal(ReservationStatus.Released, (await Gateway().GetReservationAsync(held, CancellationToken.None))!.Status);
        Assert.Equal(5m, await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task TheSweep_ReleasesHoldsPastTheTtl_AndLeavesLiveOnesAlone()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 10m, onHandBoxes: 5m);
        await VerifyAsync(world);
        var late = await BuildOrderAsync(world, requestedTablets: 10m);
        _clock.UtcNow += TimeSpan.FromHours(20);
        await VerifyAsync(late);

        _clock.UtcNow += TimeSpan.FromHours(5); // first hold is 25 h old, second 5 h
        var job = new ReleaseExpiredPharmacyReservationsJob(_fixture.DbContext, Gateway(), _clock, NullLogger<ReleaseExpiredPharmacyReservationsJob>.Instance);
        var released = await job.RunAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, released);
        var first = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        var second = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == late.OrderId);
        Assert.Null(first.StockReservationId);
        Assert.NotNull(second.StockReservationId);
        Assert.Equal(ReservationStatus.Active, (await Gateway().GetReservationAsync(second.StockReservationId!.Value, CancellationToken.None))!.Status);
        Assert.Equal(4m, await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task AvailabilityPanel_SaysWhoTheReservedFigureIsFor()
    {
        var world = await BuildWorldAsync(isControlled: true, requestedTablets: 30m, onHandBoxes: 5m);
        await VerifyAsync(world);

        var reader = new FakeCurrentUserService { UserId = Guid.NewGuid(), GrantedPermissions = ["pharmacy:stock:read", "pharmacy:orders:read"] };
        var handler = new PharmacyAvailabilityQueryHandler(
            _fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new PharmacyAvailabilityCache(_clock), _clock,
            Options.Create(new PharmacyOptions()), reader);

        var result = await handler.Handle(new PharmacyAvailabilityQuery(world.LocationId, MedicationProductId: world.ProductId), CancellationToken.None);
        var product = Assert.Single(result.Value.Products);
        Assert.Equal(3m, product.Quantities.Reserved);
        var hold = Assert.Single(product.ReservedForOrders);
        Assert.Equal(world.OrderId, hold.PharmacyOrderId);
        Assert.Equal("Test Patient", hold.PatientName);
        Assert.Equal(3m, hold.RemainingQuantity);
        Assert.Equal("LOT-A", hold.LotNumber);

        // Without the orders permission the hold is still counted, but nobody is named.
        var stockOnly = new FakeCurrentUserService { UserId = Guid.NewGuid(), GrantedPermissions = ["pharmacy:stock:read"] };
        var narrow = new PharmacyAvailabilityQueryHandler(
            _fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new PharmacyAvailabilityCache(_clock), _clock,
            Options.Create(new PharmacyOptions()), stockOnly);
        var anonymous = Assert.Single((await narrow.Handle(new PharmacyAvailabilityQuery(world.LocationId, MedicationProductId: world.ProductId), CancellationToken.None)).Value.Products);
        Assert.Null(Assert.Single(anonymous.ReservedForOrders).PatientName);
    }

    [Fact]
    public async Task Policy_FacilityRow_OverridesTheBuiltIn()
    {
        var world = await BuildWorldAsync(isControlled: false, requestedTablets: 10m, onHandBoxes: 5m);
        var save = new SavePharmacyReservationPolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await save.Handle(new SavePharmacyReservationPolicyCommand(world.FacilityId, false, false, false, null, ReserveAllByDefault: true, ReservationTtlHours: 6), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var resolved = await new PharmacyReservationPolicyResolver(_fixture.DbContext).ResolveAsync(world.FacilityId, CancellationToken.None);
        Assert.Equal(("Facility", true, 6), (resolved.Source, resolved.ReserveAllByDefault, resolved.ReservationTtlHours));

        await VerifyAsync(world);
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.NotNull(order.StockReservationId);
        Assert.Equal(_clock.UtcNow.AddHours(6), (await Gateway().GetReservationAsync(order.StockReservationId!.Value, CancellationToken.None))!.ExpiresAt);
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid MedicationOrderId, Guid PatientId, Guid EncounterId, Guid ConceptId, Guid ProductId, Guid ItemId,
        Guid WarehouseId, Guid LocationId, Guid FacilityId, Guid LotId, Guid PharmacistId, Guid CheckerId);

    private async Task<Application.Common.Models.Result<VerificationResultDto>> VerifyAsync(World world)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    /// <summary>Another order for the same patient and medication at the same location.</summary>
    private async Task<World> BuildOrderAsync(World world, decimal requestedTablets)
    {
        var db = _fixture.DbContext;
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();
        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId, requestedQuantity: requestedTablets, endDate: new DateOnly(2026, 6, 8));
        order.AssignToLocation(world.LocationId);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return world with { OrderId = order.Id, MedicationOrderId = medicationOrder.Id };
    }

    /// <summary>Boxes of ten tablets, one lot (2027), on hand in boxes; an order for the tablets requested, seven days long.</summary>
    private async Task<World> BuildWorldAsync(bool isControlled, decimal requestedTablets, decimal onHandBoxes)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var organization = Domain.Entities.Hr.Organization.Create("ORG", "GreenLand");
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        var facility = Domain.Entities.Hr.Facility.Create(organization.Id, "NORTH", "North", Domain.Entities.Hr.FacilityType.Hospital);
        db.Facilities.Add(facility);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var checker = AppUser.Create("checker", "hash", PersonName.Create("Chris", "Check"), ContactInfo.Create("checker@example.test"));
        db.AppUsers.AddRange(pharmacist, checker);
        _currentUser.UserId = pharmacist.Id;
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store", facilityId: facility.Id);
        db.Warehouses.Add(warehouse);
        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var box = UnitOfMeasure.Create("BOX", "Box");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.AddRange(box, tablet);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id, allowsControlledDrugs: true);
        db.PharmacyLocations.Add(location);
        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: isControlled, controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null);
        db.MedicationConcepts.Add(concept);
        var item = Item.Create("DRUG-BOX", "Amoxicillin 500 mg tablets (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 10m, packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        db.MedicationProducts.Add(product);
        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 6, 30));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();
        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, onHandBoxes));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();
        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, requestedQuantity: requestedTablets, endDate: new DateOnly(2026, 6, 8));
        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, medicationOrder.Id, patient.Id, encounter.Id, concept.Id, product.Id, item.Id, warehouse.Id, location.Id, facility.Id, lot.Id, pharmacist.Id, checker.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
