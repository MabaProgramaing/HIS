using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-073 (spec §10): the lot is a policy decision. FEFO suggests the soonest-expiring eligible
/// lot; a lot that would leave the patient short of shelf life is blocked; a recalled or expired
/// lot is never a candidate; departing from the suggestion needs the policy's permission and a
/// coded reason; the Inventory issue is then lot-explicit.
/// </summary>
public class LotSelectionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, new InventoryStockGateway(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator),
            new ControlledDrugRegistrar(_fixture.DbContext), _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext), LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    // ---- Suggestion --------------------------------------------------------------------------

    [Fact]
    public async Task SuggestLots_Fefo_PutsTheSoonestEligibleLotFirst_AndNeverListsRecalledOrExpiredStock()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 5m);      // expires 2026-07-31: 60 days left
        Balance(world, world.LotNextYear, 20m); // 2027-06-30
        Balance(world, world.LotPast, 3m);      // expired
        Balance(world, world.LotRecalled, 8m);  // recall-blocked
        await SaveAsync();

        var result = await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, world.OrderId, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var s = result.Value;
        Assert.Equal(LotSelectionRule.Fefo, s.Rule);
        Assert.Equal(10, s.TreatmentDurationDays);
        Assert.Equal(7, s.ShelfLifeMarginDays);
        Assert.Equal(17, s.RequiredShelfLifeDays);
        Assert.Equal(["LOT-JULY", "LOT-NEXT-YEAR"], s.Lots.Select(l => l.LotNumber).ToList());
        Assert.Equal(world.LotJuly, s.SuggestedStockLotId);
        Assert.True(s.Lots[0].IsSuggested);
        Assert.Equal(60, s.Lots[0].RemainingShelfLifeDays);
        Assert.Equal(50m, s.Lots[0].AvailableDispensingUnits);
        Assert.Equal("BuiltIn", (await new LotSelectionPolicyResolver(_fixture.DbContext).ResolveAsync(null, CancellationToken.None)).Source);
    }

    [Fact]
    public async Task SuggestLots_BlocksALot_WhoseShelfLifeDoesNotCoverTheTreatmentPlusMargin()
    {
        // A 60-day course with the default 7-day margin needs 67 days; the July lot has 60.
        var world = await BuildWorldAsync(treatmentDays: 60);
        Balance(world, world.LotJuly, 5m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();

        var s = (await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, world.OrderId, CancellationToken.None)).Value;

        Assert.Equal(67, s.RequiredShelfLifeDays);
        Assert.False(s.Lots[0].IsEligible);
        Assert.Equal(LotBlockReason.RemainingShelfLifeTooShort, s.Lots[0].BlockReason);
        Assert.False(s.Lots[0].IsSuggested);
        Assert.Equal(world.LotNextYear, s.SuggestedStockLotId);
    }

    [Fact]
    public async Task SuggestLots_FollowsTheMedicationsRule_FifoAndSpecificLot()
    {
        var world = await BuildWorldAsync(treatmentDays: 5);
        Balance(world, world.LotJuly, 5m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();

        // FIFO: the lot received first (created first) leads, even though it expires later.
        await SetRuleAsync(world.ConceptId, LotSelectionRule.Fifo);
        var fifo = (await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, world.OrderId, CancellationToken.None)).Value;
        Assert.Equal(["LOT-NEXT-YEAR", "LOT-JULY"], fifo.Lots.Select(l => l.LotNumber).ToList());
        Assert.Equal(world.LotNextYear, fifo.SuggestedStockLotId);

        // Specific lot: the list is there to choose from, but nothing is suggested.
        await SetRuleAsync(world.ConceptId, LotSelectionRule.SpecificLotRequired);
        var specific = (await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, world.OrderId, CancellationToken.None)).Value;
        Assert.Null(specific.SuggestedStockLotId);
        Assert.All(specific.Lots, l => Assert.False(l.IsSuggested));
        Assert.All(specific.Lots, l => Assert.True(l.IsEligible));
    }

    [Fact]
    public async Task Policy_FacilityRowWinsOverEnterpriseDefault_AndTheMarginMoves()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 5m);
        await SaveAsync();

        var save = new SaveLotSelectionPolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await save.Handle(new SaveLotSelectionPolicyCommand(null, 30, true, false), CancellationToken.None)).IsSuccess);
        Assert.True((await save.Handle(new SaveLotSelectionPolicyCommand(world.FacilityId, 60, false, true), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var resolver = new LotSelectionPolicyResolver(_fixture.DbContext);
        var enterprise = await resolver.ResolveAsync(Guid.NewGuid(), CancellationToken.None);
        var facility = await resolver.ResolveAsync(world.FacilityId, CancellationToken.None);
        Assert.Equal(("Enterprise", 30, true, false), (enterprise.Source, enterprise.ShelfLifeMarginDays, enterprise.AllowLotOverride, enterprise.AllowShortShelfLifeOverride));
        Assert.Equal(("Facility", 60, false, true), (facility.Source, facility.ShelfLifeMarginDays, facility.AllowLotOverride, facility.AllowShortShelfLifeOverride));

        // The location's facility policy: 10 + 60 = 70 days needed, the July lot (60) is blocked.
        var s = (await LotSelection().EvaluateAsync(world.ProductId, world.LocationId, world.OrderId, CancellationToken.None)).Value;
        Assert.Equal(70, s.RequiredShelfLifeDays);
        Assert.False(s.Lots[0].IsEligible);
        Assert.Null(s.SuggestedStockLotId);
    }

    // ---- The dispense enforces it ---------------------------------------------------------------

    [Fact]
    public async Task FinalizeDispense_WithNoLotNamed_IssuesTheSuggestedLotExplicitly()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 5m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m)]), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == result.Value);
        Assert.Equal(world.LotJuly, line.StockLotId);
        Assert.Equal("LOT-JULY", line.LotNumber);
        Assert.False(line.IsLotOverride);

        var issue = await _fixture.DbContext.InventoryTransactions.AsNoTracking().SingleAsync(t => t.Id == line.InventoryTransactionId);
        Assert.Equal(world.LotJuly, issue.StockLotId);
    }

    [Fact]
    public async Task FinalizeDispense_RefusesTheShortLot_WithoutTheShortShelfLifeOverride_AndRecordsItWithOne()
    {
        var world = await BuildWorldAsync(treatmentDays: 60);
        Balance(world, world.LotJuly, 5m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();
        await VerifyAsync(world);

        var refused = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 10m, world.LotJuly, LotOverrideReasonItemId: world.OverrideReasonId)]),
            CancellationToken.None);
        Assert.Equal("Dispense.LotShelfLifeTooShort", refused.FirstError.Code);

        var save = new SaveLotSelectionPolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await save.Handle(new SaveLotSelectionPolicyCommand(null, 7, true, AllowShortShelfLifeOverride: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var withoutReason = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m, world.LotJuly)]),
            CancellationToken.None);
        Assert.Equal("Dispense.LotOverrideNeedsReason", withoutReason.FirstError.Code);

        var overridden = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 10m, world.LotJuly, LotOverrideReasonItemId: world.OverrideReasonId, LotOverrideComment: "Five-day course only")]),
            CancellationToken.None);
        Assert.True(overridden.IsSuccess, overridden.IsFailure ? overridden.FirstError.Message : null);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == overridden.Value);
        Assert.True(line.IsLotOverride);
        Assert.Equal(world.OverrideReasonId, line.LotOverrideReasonItemId);
        Assert.Equal("Five-day course only", line.LotOverrideComment);
        Assert.Equal(world.LotJuly, line.StockLotId);
    }

    [Fact]
    public async Task FinalizeDispense_ANonSuggestedEligibleLot_NeedsPolicyAndAReason_AndARecalledLotIsNeverAccepted()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 5m);
        Balance(world, world.LotNextYear, 20m);
        Balance(world, world.LotRecalled, 8m);
        await SaveAsync();
        await VerifyAsync(world);

        // Eligible but not the suggestion, with a reason: allowed by the built-in policy and marked.
        var chosen = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 10m, world.LotNextYear, LotOverrideReasonItemId: world.OverrideReasonId)]),
            CancellationToken.None);
        Assert.True(chosen.IsSuccess, chosen.IsFailure ? chosen.FirstError.Message : null);
        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == chosen.Value);
        Assert.True(line.IsLotOverride);
        Assert.Equal(world.LotNextYear, line.StockLotId);

        // The recalled lot is not a candidate at all, reason or no reason.
        var recalled = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 10m, world.LotRecalled, LotOverrideReasonItemId: world.OverrideReasonId)]),
            CancellationToken.None);
        Assert.Equal("Dispense.LotNotEligible", recalled.FirstError.Code);

        // Policy forbids overrides: the same choice is refused.
        var save = new SaveLotSelectionPolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await save.Handle(new SaveLotSelectionPolicyCommand(null, 7, AllowLotOverride: false, AllowShortShelfLifeOverride: false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var forbidden = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 10m, world.LotNextYear, LotOverrideReasonItemId: world.OverrideReasonId)]),
            CancellationToken.None);
        Assert.Equal("Dispense.LotOverrideNotAllowed", forbidden.FirstError.Code);
    }

    [Fact]
    public async Task FinalizeDispense_SpecificLotRequired_RefusesAnImplicitLot()
    {
        var world = await BuildWorldAsync(treatmentDays: 5);
        Balance(world, world.LotJuly, 5m);
        await SaveAsync();
        await SetRuleAsync(world.ConceptId, LotSelectionRule.SpecificLotRequired);
        await VerifyAsync(world);

        var implicitLot = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m)]), CancellationToken.None);
        Assert.Equal("Dispense.LotRequired", implicitLot.FirstError.Code);

        // Naming the lot is not an override under this rule: no reason needed.
        var named = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m, world.LotJuly)]), CancellationToken.None);
        Assert.True(named.IsSuccess, named.IsFailure ? named.FirstError.Message : null);
        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == named.Value);
        Assert.False(line.IsLotOverride);
    }

    // ---- Helpers -------------------------------------------------------------------------------

    // ---- Drawing on more than one lot (spec §10; HIS-106) --------------------------------------
    //
    // Before this, a short first lot meant Inventory refused the whole line, and the pharmacist's
    // options were to split the line by hand or reach past the oldest stock and break FEFO.

    [Fact]
    public void TheAllocator_FillsInPolicyOrder_AndTakesOnlyWhatIsNeeded()
    {
        var candidates = new[]
        {
            new LotCandidate(Guid.CreateVersion7(), 2m, 1, "LOT-A", null),
            new LotCandidate(Guid.CreateVersion7(), 20m, 2, "LOT-B", null),
        };

        var allocation = LotAllocator.Allocate(candidates, 3m);

        Assert.True(allocation.IsComplete);
        Assert.Equal(2, allocation.Shares.Count);
        Assert.Equal(2m, allocation.Shares[0].Quantity);
        Assert.Equal(1m, allocation.Shares[1].Quantity);
        Assert.Equal(3m, allocation.Shares.Sum(s => s.Quantity));

        // Rank order, not the order the caller happened to pass them in.
        Assert.Equal(candidates[0].StockLotId, allocation.Shares[0].StockLotId);
    }

    [Fact]
    public void TheAllocator_ReportsTheShortfall_RatherThanReturningAPartialFill()
    {
        var candidates = new[] { new LotCandidate(Guid.CreateVersion7(), 2m, 1, "LOT-A", null) };

        var allocation = LotAllocator.Allocate(candidates, 5m);

        // The shares are there to be reported on, never to be issued: IsComplete is the gate.
        Assert.False(allocation.IsComplete);
        Assert.Equal(3m, allocation.Shortfall);
        Assert.Equal(2m, allocation.Shares.Single().Quantity);
    }

    [Fact]
    public async Task FinalizeDispense_WhenTheFirstLotIsShort_SpreadsTheQuantityAcrossLotsInPolicyOrder()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 2m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();
        await VerifyAsync(world);

        // Three boxes wanted, two in the soonest-expiring lot: the rest comes from the next one
        // rather than the line being refused.
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m)]), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == result.Value);

        var allocations = await _fixture.DbContext.DispenseLineLotAllocations.AsNoTracking()
            .Where(a => a.DispenseLineId == line.Id)
            .OrderBy(a => a.Rank)
            .ToListAsync();

        Assert.Equal(2, allocations.Count);
        Assert.Equal(world.LotJuly, allocations[0].StockLotId);
        Assert.Equal(2m, allocations[0].Quantity);
        Assert.Equal(world.LotNextYear, allocations[1].StockLotId);
        Assert.Equal(1m, allocations[1].Quantity);

        // The line still answers "which lot" with the primary one, so every reader written before
        // allocations existed keeps working.
        Assert.Equal(world.LotJuly, line.StockLotId);
        Assert.Equal("LOT-JULY", line.LotNumber);

        // One ledger movement per lot: a blended issue could not answer how much of THIS lot the
        // patient received, which is the question a recall asks.
        var issues = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(x => allocations.Select(a => a.InventoryTransactionId).Contains(x.Id))
            .ToListAsync();

        Assert.Equal(2, issues.Count);
        Assert.Equal(2, issues.Select(i => i.StockLotId).Distinct().Count());
        Assert.Contains(issues, i => i.StockLotId == world.LotJuly && i.Quantity == 2m);
        Assert.Contains(issues, i => i.StockLotId == world.LotNextYear && i.Quantity == 1m);

        // Each lot's movement keeps its own idempotency key, so a retry reconciles lot by lot.
        Assert.Equal(2, allocations.Select(a => a.InventoryTransactionId).Distinct().Count());
    }

    [Fact]
    public async Task FinalizeDispense_WhenTheEligibleLotsCannotCoverTheQuantity_RefusesWithTheShortfall_AndIssuesNothing()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 2m);
        await SaveAsync();
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 50m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.LotsCannotCoverQuantity", result.FirstError.Code);

        // The numbers are the point: "3 short" tells a pharmacist whether to wait for a delivery.
        Assert.Contains("3", result.FirstError.Message);

        // Nothing dispensed, and above all nothing issued: a line that quietly hands over 2 of 5 is a
        // missed dose nobody was told about.
        Assert.Empty(await _fixture.DbContext.DispenseLines.AsNoTracking().ToListAsync());
        Assert.Empty(await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(x => x.Type == InventoryTransactionType.Issue).ToListAsync());
    }

    /// <summary>
    /// Naming a lot is asking for that stock specifically, so a short named lot is never quietly
    /// topped up from the next one — the pharmacist would not expect two lots in the bag.
    ///
    /// What happens instead is what HIS-075 settled for every other short line, and HIS-106 did not
    /// change it: Inventory refuses, the dispense is recorded StockIssuePending with the reason, and
    /// "Retry issue" re-sends it once the stock arrives. Refusing the command here would throw the
    /// dispense away along with its reason and leave nothing to retry.
    /// </summary>
    [Fact]
    public async Task FinalizeDispense_ANamedLotIsNotToppedUpFromTheNextOne_ItWaitsForStock()
    {
        var world = await BuildWorldAsync(treatmentDays: 10);
        Balance(world, world.LotJuly, 2m);
        Balance(world, world.LotNextYear, 20m);
        await SaveAsync();
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 30m, world.LotJuly)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().SingleAsync(d => d.Id == result.Value);
        Assert.Equal(DispenseStatus.StockIssuePending, dispense.Status);
        Assert.Contains("Stock.InsufficientStock", dispense.StockCommitError);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == dispense.Id);

        // The point of the test: one allocation, for the lot that was named, and nothing was taken
        // from the lot next to it.
        var allocations = await _fixture.DbContext.DispenseLineLotAllocations.AsNoTracking()
            .Where(a => a.DispenseLineId == line.Id).ToListAsync();

        Assert.Equal(world.LotJuly, Assert.Single(allocations).StockLotId);
        Assert.DoesNotContain(allocations, a => a.StockLotId == world.LotNextYear);

        Assert.Empty(await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(x => x.Type == InventoryTransactionType.Issue).ToListAsync());
    }

    private sealed record World(
        Guid OrderId, Guid ConceptId, Guid ProductId, Guid ItemId, Guid WarehouseId, Guid LocationId, Guid FacilityId,
        Guid LotJuly, Guid LotNextYear, Guid LotPast, Guid LotRecalled, Guid OverrideReasonId);

    private void Balance(World world, Guid lotId, decimal boxes) =>
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(world.ItemId, world.WarehouseId, null, lotId, StockStatus.Available, boxes));

    private async Task SaveAsync()
    {
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task SetRuleAsync(Guid conceptId, LotSelectionRule rule)
    {
        var concept = await _fixture.DbContext.MedicationConcepts.SingleAsync(c => c.Id == conceptId);
        concept.SetLotSelectionRule(rule);
        await SaveAsync();
    }

    private async Task VerifyAsync(World world)
    {
        var handler = new VerifyPharmacyOrderCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));
        var result = await handler.Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Boxes of ten tablets; four lots: July 2026 (60 days out), June 2027, one expired, one recalled. An order for <paramref name="treatmentDays"/> from today.</summary>
    private async Task<World> BuildWorldAsync(int treatmentDays)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var reasons = ClinicalCatalog.Create("reason-lot-override", "Lot Override Reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(reasons);
        var organization = Domain.Entities.Hr.Organization.Create("ORG", "GreenLand");
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        var reason = ClinicalCatalogItem.Create(reasons.Id, "SHORT-COURSE", "Short course; shelf life is sufficient");
        db.ClinicalCatalogItems.Add(reason);
        var facility = Domain.Entities.Hr.Facility.Create(organization.Id, "NORTH", "North", Domain.Entities.Hr.FacilityType.Hospital);
        db.Facilities.Add(facility);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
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

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);
        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        var item = Item.Create("DRUG-BOX", "Amoxicillin 500 mg tablets (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 10m, packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id);
        db.MedicationProducts.Add(product);

        // Received order matters for FIFO: next-year first, then July.
        var lotNextYear = StockLot.Create(item.Id, "LOT-NEXT-YEAR", new DateOnly(2027, 6, 30));
        db.StockLots.Add(lotNextYear);
        await db.SaveChangesAsync();
        var lotJuly = StockLot.Create(item.Id, "LOT-JULY", new DateOnly(2026, 7, 31));
        var lotPast = StockLot.Create(item.Id, "LOT-PAST", new DateOnly(2026, 5, 1));
        var lotRecalled = StockLot.Create(item.Id, "LOT-RECALLED", new DateOnly(2027, 1, 1));
        lotRecalled.BlockForRecall();
        db.StockLots.AddRange(lotJuly, lotPast, lotRecalled);
        await db.SaveChangesAsync();

        // SQLite keeps CreatedAt at the interceptor's resolution; make the FIFO order unambiguous.
        var created = await db.StockLots.Where(l => l.ItemId == item.Id).ToListAsync();
        foreach (var lot in created)
        {
            var offset = lot.LotNumber == "LOT-NEXT-YEAR" ? -2 : lot.LotNumber == "LOT-JULY" ? -1 : 0;
            db.Entry(lot).Property(l => l.CreatedAt).CurrentValue = _clock.UtcNow.AddDays(offset);
        }

        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();
        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, endDate: new DateOnly(2026, 6, 1).AddDays(treatmentDays));
        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, concept.Id, product.Id, item.Id, warehouse.Id, location.Id, facility.Id,
            lotJuly.Id, lotNextYear.Id, lotPast.Id, lotRecalled.Id, reason.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
