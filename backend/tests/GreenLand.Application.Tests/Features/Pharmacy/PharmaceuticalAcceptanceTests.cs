using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-077 (spec §11): a received medication lot the policy covers waits for a pharmacist. While it
/// waits, dispensing will not select it; accepting makes it selectable; rejecting keeps it out and
/// asks Inventory to quarantine what arrived. The checks are recorded as facts, and accepting while
/// declaring a required check unseen is refused rather than quietly stored.
/// </summary>
public class PharmaceuticalAcceptanceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private PharmaceuticalAcceptancePolicyResolver Resolver() => new(_fixture.DbContext);

    private GoodsReceivedPharmaceuticalAcceptanceProjector Projector() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, Resolver(), NullLogger<GoodsReceivedPharmaceuticalAcceptanceProjector>.Instance);

    private RecordPharmaceuticalAcceptanceCommandHandler DecisionHandler() =>
        new(
            _fixture.DbContext,
            new InventoryStockGateway(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator),
            _fixture.UnitOfWork,
            _currentUser,
            _clock,
            NullLogger<RecordPharmaceuticalAcceptanceCommandHandler>.Instance);

    private LotSelectionService LotSelection() =>
        new(
            _fixture.DbContext,
            new PharmacyUnitConversionService(_fixture.DbContext),
            new LotSelectionPolicyResolver(_fixture.DbContext),
            new PharmaceuticalAcceptanceGate(_fixture.DbContext),
            new ColdChainGate(_fixture.DbContext),
            _clock);

    [Fact]
    public async Task AControlledLot_IsRaisedForAcceptance_AndIsNotDispensableWhilePending()
    {
        var world = await BuildWorldAsync();
        await ReceiveAsync(world);

        var acceptance = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        Assert.Equal(PharmaceuticalAcceptanceOutcome.Pending, acceptance.Outcome);
        Assert.Equal(world.LotId, acceptance.StockLotId);
        Assert.Equal(60m, acceptance.ReceivedQuantity);
        Assert.True(acceptance.RequiresColdChainEvidence);
        // The delivery carried a different manufacturer than the pharmacy's approved one.
        Assert.Equal(world.ApprovedManufacturerId, acceptance.ExpectedManufacturerId);
        Assert.Equal(world.OtherManufacturerId, acceptance.ReceivedManufacturerId);

        var suggestions = await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, null, CancellationToken.None);

        Assert.True(suggestions.IsSuccess, suggestions.IsFailure ? suggestions.FirstError.Message : null);

        var lot = Assert.Single(suggestions.Value.Lots);

        Assert.False(lot.IsEligible);
        Assert.Equal(LotBlockReason.PendingPharmaceuticalAcceptance, lot.BlockReason);
        Assert.Null(suggestions.Value.SuggestedStockLotId);
    }

    [Fact]
    public async Task Accepting_MakesTheLotDispensable()
    {
        var world = await BuildWorldAsync();
        await ReceiveAsync(world);

        var acceptance = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        var result = await DecisionHandler().Handle(
            new RecordPharmaceuticalAcceptanceCommand(
                acceptance.Id, Accept: true, ManufacturerApproved: true, ColdChainEvidenceSeen: true,
                CertificateOfAnalysisSeen: false, LotAndExpiryLegible: true, Comments: "Data logger within range."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var decided = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        Assert.Equal(PharmaceuticalAcceptanceOutcome.Accepted, decided.Outcome);
        Assert.Equal(_currentUser.UserId, decided.DecidedByUserId);
        Assert.Equal(_clock.UtcNow, decided.DecidedAt);
        Assert.Null(decided.QuarantineTransactionId);

        var suggestions = await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, null, CancellationToken.None);
        var lot = Assert.Single(suggestions.Value.Lots);

        Assert.True(lot.IsEligible);
        Assert.Equal(LotBlockReason.None, lot.BlockReason);
        Assert.Equal(world.LotId, suggestions.Value.SuggestedStockLotId);
    }

    [Fact]
    public async Task Rejecting_QuarantinesTheStock_AndKeepsTheLotOutOfDispensing()
    {
        var world = await BuildWorldAsync();
        await ReceiveAsync(world);

        var acceptance = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        var result = await DecisionHandler().Handle(
            new RecordPharmaceuticalAcceptanceCommand(
                acceptance.Id, Accept: false, ManufacturerApproved: false, ColdChainEvidenceSeen: false,
                CertificateOfAnalysisSeen: false, LotAndExpiryLegible: true,
                RejectionReasonItemId: world.RejectionReasonId, Comments: "Arrived at 14 C."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var decided = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        Assert.Equal(PharmaceuticalAcceptanceOutcome.Rejected, decided.Outcome);
        Assert.Equal(world.RejectionReasonId, decided.RejectionReasonItemId);
        Assert.False(decided.ManufacturerApproved);
        Assert.NotNull(decided.QuarantineTransactionId);

        var quarantined = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Quarantine)
            .SumAsync(b => b.QuantityOnHand);

        var available = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(60m, quarantined);
        Assert.Equal(0m, available);

        var suggestions = await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, null, CancellationToken.None);

        // Nothing is on the shelf any more, and the lot would be blocked even if it were.
        Assert.Empty(suggestions.Value.Lots);
    }

    [Fact]
    public async Task Accepting_WithoutTheColdChainEvidenceThePolicyDemands_IsRefused()
    {
        var world = await BuildWorldAsync();
        await ReceiveAsync(world);

        var acceptance = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        var result = await DecisionHandler().Handle(
            new RecordPharmaceuticalAcceptanceCommand(
                acceptance.Id, Accept: true, ManufacturerApproved: true, ColdChainEvidenceSeen: false,
                CertificateOfAnalysisSeen: false, LotAndExpiryLegible: true),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PharmaceuticalAcceptance.ChecksIncomplete", result.FirstError.Code);

        var untouched = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        Assert.Equal(PharmaceuticalAcceptanceOutcome.Pending, untouched.Outcome);
    }

    [Fact]
    public async Task ASecondDecisionOnTheSameLot_IsRefused()
    {
        var world = await BuildWorldAsync();
        await ReceiveAsync(world);

        var acceptance = await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().SingleAsync();

        await DecisionHandler().Handle(
            new RecordPharmaceuticalAcceptanceCommand(
                acceptance.Id, Accept: true, ManufacturerApproved: true, ColdChainEvidenceSeen: true,
                CertificateOfAnalysisSeen: false, LotAndExpiryLegible: true),
            CancellationToken.None);

        var second = await DecisionHandler().Handle(
            new RecordPharmaceuticalAcceptanceCommand(
                acceptance.Id, Accept: false, ManufacturerApproved: false, ColdChainEvidenceSeen: false,
                CertificateOfAnalysisSeen: false, LotAndExpiryLegible: false,
                RejectionReasonItemId: world.RejectionReasonId),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("PharmaceuticalAcceptance.AlreadyDecided", second.FirstError.Code);
    }

    [Fact]
    public async Task ARedeliveredReceiptEvent_DoesNotRaiseTheSameLineTwice()
    {
        var world = await BuildWorldAsync();

        await ReceiveAsync(world);
        await ReceiveAsync(world, postReceipt: false);

        Assert.Single(await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AnUncoveredMedication_IsNotGatedAtAll()
    {
        // The default scope is controlled/high-alert; this world's product is neither.
        var world = await BuildWorldAsync(isControlled: false, requiresRefrigeration: false);
        await ReceiveAsync(world);

        Assert.Empty(await _fixture.DbContext.PharmaceuticalAcceptances.AsNoTracking().ToListAsync());

        var suggestions = await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, null, CancellationToken.None);
        var lot = Assert.Single(suggestions.Value.Lots);

        Assert.True(lot.IsEligible);
    }

    private sealed record World(
        Guid LocationId,
        Guid WarehouseId,
        Guid ProductId,
        Guid ConceptId,
        Guid ItemId,
        Guid LotId,
        Guid ReceiptId,
        Guid ApprovedManufacturerId,
        Guid OtherManufacturerId,
        Guid RejectionReasonId);

    /// <summary>
    /// One pharmacy, one controlled refrigerated product whose approved manufacturer is not the one
    /// that delivered, and a posted goods receipt of 60 units already on the shelf as Available.
    /// </summary>
    private async Task<World> BuildWorldAsync(bool isControlled = true, bool requiresRefrigeration = true)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var reasonCatalog = ClinicalCatalog.Create("acceptance-rejection-reason", "Acceptance rejection reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(reasonCatalog);
        await db.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "COLD-CHAIN", "Cold chain broken in transit");
        db.ClinicalCatalogItems.Add(reason);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);

        // The decision is stamped with the signed-in user and that column is a real foreign key, so
        // the caller has to be someone who exists.
        _currentUser.UserId = pharmacist.Id;

        var warehouse = Warehouse.Create("PH-A", "Outpatient pharmacy");
        db.Warehouses.Add(warehouse);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(tablet);

        var approved = Manufacturer.Create("ACME", "Acme Pharma");
        var other = Manufacturer.Create("GENCO", "Genco Labs");
        db.Manufacturers.AddRange(approved, other);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("LOC-A", "Outpatient", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId);
        concept.Update(
            "Morphine 10 mg", null, catalogs.DoseFormId, catalogs.RouteId, "10 mg",
            null, null, null, null,
            isControlled: isControlled, controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null,
            isHighAlert: false, lasaGroupItemId: null,
            antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
            requiresRefrigeration: requiresRefrigeration, storageConditionItemId: null,
            isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
            requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
            medicationDefinitionId: null, standardCode: null, codingSystem: null,
            effectiveFrom: null, effectiveTo: null);
        db.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-1", "Morphine 10 mg ampoule", category.Id, tablet.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "MORPH-A", "Morphine", item.Id, 1m, manufacturerId: approved.Id,
            dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        db.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-1", new DateOnly(2027, 12, 31), manufacturerId: other.Id);
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        // The receipt, and the stock it put on the shelf. Inventory's own inspection is assumed done:
        // this test is about the pharmacy's gate, not Inventory's.
        var supplier = Supplier.Create("SUP", "Acme Distribution");
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();

        var purchaseOrder = PurchaseOrder.Create(_ => "PO-1", supplier.Id, warehouse.Id);
        purchaseOrder.AddLine(item.Id, 60m, unitCost: 1.5m);
        db.PurchaseOrders.Add(purchaseOrder);
        await db.SaveChangesAsync();

        var poLine = purchaseOrder.Lines.Single();

        var receipt = GoodsReceipt.Create(_ => "GRN-1", purchaseOrder.Id, warehouse.Id, _clock.UtcNow, receivedByUserId: pharmacist.Id);
        var receiptLine = receipt.AddLine(
            poLine.Id, item.Id, 60m, unitCost: 1.5m, lotNumber: "LOT-1",
            expiryDate: new DateOnly(2027, 12, 31), manufacturerId: other.Id);
        receiptLine.AttachStockLot(lot.Id);
        db.GoodsReceipts.Add(receipt);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 60m));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            location.Id, warehouse.Id, product.Id, concept.Id, item.Id, lot.Id, receipt.Id,
            approved.Id, other.Id, reason.Id);
    }

    /// <summary>Delivers the receipt event the projector listens for, as the outbox dispatcher would.</summary>
    private async Task ReceiveAsync(World world, bool postReceipt = true)
    {
        _ = postReceipt;

        var message = new IntegrationEvent(
            Guid.NewGuid(),
            InventoryEventTypes.GoodsReceived,
            1,
            _clock.UtcNow,
            "GoodsReceipt",
            world.ReceiptId,
            Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["goodsReceiptId"] = world.ReceiptId.ToString(),
                ["warehouseId"] = world.WarehouseId.ToString(),
            });

        await Projector().Handle(new IntegrationEventNotification(message), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
