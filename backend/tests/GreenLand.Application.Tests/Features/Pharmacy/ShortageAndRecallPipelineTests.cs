using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Recalls;
using GreenLand.Application.Features.Pharmacy.Shortages;
using GreenLand.Application.Features.Pharmacy.Substitution;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.Extensions.Options;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Shortages, governed substitution and the clinical half of a recall (spec §39, §40): the board reads
/// live stock through the gateway, a substitution only travels an approved alternative relationship,
/// and a recall reaches the doses that already left.
/// </summary>
public class ShortageAndRecallPipelineTests : IDisposable
{
    // Postgres since HIS-052: the shortage board reads days of cover through the stock gateway, and
    // that windows the ledger on CreatedAt -- a DateTimeOffset comparison SQLite cannot translate.
    private readonly PostgresFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private DeclareShortageCommandHandler DeclareShortage() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private ShortageLifecycleHandler ShortageLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private GetShortageBoardQueryHandler ShortageBoard() => new(_fixture.DbContext, Gateway());

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private GenerateRecallFollowUpsCommandHandler GenerateFollowUps() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private RecordRecallFollowUpCommandHandler RecordFollowUp() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private GetRecallReconciliationQueryHandler Reconciliation() =>
        new(new RecallReconciliationReader(_fixture.DbContext));

    // ---- Shortages ------------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task DeclareShortage_TwiceForTheSameScope_IsRefused()
    {
        var world = await BuildWorldAsync();

        var first = await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Critical, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Limited, new DateOnly(2026, 6, 2), world.ShortageReasonId),
            CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("MedicationShortage.AlreadyDeclared", duplicate.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task ShortageBoard_ReadsLiveStockAndTheOrdersTheShortageWillBite()
    {
        var world = await BuildWorldAsync(onHandQuantity: 40m);

        await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Critical, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ShortageBoard().Handle(new GetShortageBoardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var row = Assert.Single(result.Value);

        Assert.Equal(40m, row.OnHandQuantity);
        Assert.Equal(1, row.OpenOrderCount);
        Assert.Equal(1, row.AffectedPatientCount);
        Assert.True(row.HasUsableAlternative);
    }

    [RequiresPostgresFact]
    public async Task ShortageBoard_ShowsDaysOfCover_FromInventoryIssuesAndTheSupplierLeadTime()
    {
        var world = await BuildWorldAsync(onHandQuantity: 40m);

        // Sixty issued over the cover window -- two a day -- and one delivery ten days after its order.
        _fixture.DbContext.InventoryTransactions.Add(
            InventoryTransaction.Create(InventoryTransactionType.Issue, world.ItemId, world.WarehouseId, 60m));

        var supplier = Supplier.Create("SUP-PH", "Pharma Supplier");
        _fixture.DbContext.Suppliers.Add(supplier);
        await _fixture.DbContext.SaveChangesAsync();

        var po = PurchaseOrder.Create("PO-PH-1", supplier.Id, world.WarehouseId);
        po.AddLine(world.ItemId, 100m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        po.Send(_clock.UtcNow.AddDays(-20));
        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = GoodsReceipt.Create(_ => "GRN-PH-1", po.Id, world.WarehouseId, _clock.UtcNow.AddDays(-10));
        receipt.AddLine(po.Lines.First().Id, world.ItemId, 100m);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();

        await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Limited, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ShortageBoard().Handle(new GetShortageBoardQuery(), CancellationToken.None);

        var row = Assert.Single(result.Value);

        Assert.Equal(40m, row.OnHandQuantity);
        Assert.Equal(20m, row.CoverDays);
        Assert.Equal(10, row.SupplierLeadTimeDays);
        // Twenty days of cover against a ten-day lead time: an order placed now lands with a lead time to spare.
        Assert.Equal(StockCoverStatus.Covered, row.CoverStatus);
    }

    [RequiresPostgresFact]
    public async Task ShortageBoard_WithNothingIssued_HasNoCoverFigureAndNoLeadTime()
    {
        var world = await BuildWorldAsync(onHandQuantity: 40m);

        await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Critical, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var row = Assert.Single((await ShortageBoard().Handle(new GetShortageBoardQuery(), CancellationToken.None)).Value);

        Assert.Null(row.CoverDays);
        Assert.Null(row.SupplierLeadTimeDays);
        Assert.Equal(StockCoverStatus.Covered, row.CoverStatus);
    }

    [RequiresPostgresFact]
    public async Task ShortageBoard_WhenTheAlternativeIsAlsoShort_SaysThereIsNoUsableOne()
    {
        var world = await BuildWorldAsync();

        await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Critical, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        await DeclareShortage().Handle(
            new DeclareShortageCommand(world.AlternativeConceptId, ShortageSeverity.Unavailable, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ShortageBoard().Handle(new GetShortageBoardQuery(), CancellationToken.None);

        var affected = result.Value.First(r => r.Shortage.MedicationConceptId == world.ConceptId);

        Assert.False(affected.HasUsableAlternative);
        Assert.True(affected.Shortage.Alternatives.Single().IsAlsoShort);
    }

    [RequiresPostgresFact]
    public async Task ResolveShortage_DropsItOffTheBoard()
    {
        var world = await BuildWorldAsync();

        var declared = await DeclareShortage().Handle(
            new DeclareShortageCommand(world.ConceptId, ShortageSeverity.Critical, new DateOnly(2026, 6, 1), world.ShortageReasonId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var resolved = await ShortageLifecycle().Handle(
            new ResolveShortageCommand(declared.Value, new DateOnly(2026, 6, 20)), CancellationToken.None);

        Assert.True(resolved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var board = await ShortageBoard().Handle(new GetShortageBoardQuery(), CancellationToken.None);

        Assert.Empty(board.Value);
    }

    // ---- Substitution ---------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task Dispense_AnUngovernedAlternative_IsRefused()
    {
        var world = await BuildWorldAsync(withAlternative: false);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.AlternativeProductId, 10m, world.AlternativeLotId, SubstitutionReasonItemId: world.SubstitutionReasonId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.SubstitutionNotGoverned", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Dispense_AGovernedAlternativeWithoutAReason_IsRefused()
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.AlternativeProductId, 10m, world.AlternativeLotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.SubstitutionReasonRequired", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Dispense_AGovernedSubstitution_KeepsWhatWasOrdered()
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.AlternativeProductId, 10m, world.AlternativeLotId, SubstitutionReasonItemId: world.SubstitutionReasonId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().FirstAsync(l => l.DispenseId == result.Value);

        Assert.True(line.IsSubstitution);
        Assert.Equal(world.ConceptId, line.SubstitutedForMedicationConceptId);
        Assert.Equal(world.AlternativeConceptId, line.MedicationConceptId);
        Assert.Equal(MedicationAlternativeType.ShortageSubstitute, line.SubstitutionType);
    }

    [RequiresPostgresFact]
    public async Task Dispense_ASubstitutionThatNeedsThePrescriber_IsRefusedWithoutTheirAgreement()
    {
        var world = await BuildWorldAsync(alternativeRequiresApproval: true);
        await VerifyAsync(world);

        var refused = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.AlternativeProductId, 10m, world.AlternativeLotId, SubstitutionReasonItemId: world.SubstitutionReasonId)]),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("Dispense.SubstitutionApprovalRequired", refused.FirstError.Code);

        // HIS-097: naming a user in the request no longer satisfies the gate. Whoever held the
        // pharmacist's permission could put their own id there, and an agreement nobody recorded is
        // not an agreement -- so the dispense looks for a row the prescriber actually answered.
        var stillRefused = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [
                    new DispenseLineInput(
                        world.AlternativeProductId, 10m, world.AlternativeLotId,
                        SubstitutionReasonItemId: world.SubstitutionReasonId,
                        SubstitutionApprovedByUserId: world.PrescriberId),
                ]),
            CancellationToken.None);

        Assert.True(stillRefused.IsFailure);
        Assert.Equal("Dispense.SubstitutionApprovalRequired", stillRefused.FirstError.Code);

        var requested = await new RequestSubstitutionAcknowledgementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new RequestSubstitutionAcknowledgementCommand(
                    world.OrderId, world.AlternativeConceptId, world.SubstitutionReasonId),
                CancellationToken.None);

        Assert.True(requested.IsSuccess, requested.IsFailure ? requested.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // The prescriber answers, not the pharmacist: the one who asked cannot answer.
        var selfAnswered = await new DecideSubstitutionAcknowledgementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new DecideSubstitutionAcknowledgementCommand(requested.Value, true), CancellationToken.None);

        Assert.True(selfAnswered.IsFailure);
        Assert.Equal("Substitution.SelfAcknowledgement", selfAnswered.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var pharmacistId = _currentUser.UserId;
        _currentUser.UserId = world.PrescriberId;

        var agreed = await new DecideSubstitutionAcknowledgementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new DecideSubstitutionAcknowledgementCommand(requested.Value, true), CancellationToken.None);

        Assert.True(agreed.IsSuccess, agreed.IsFailure ? agreed.FirstError.Message : null);

        _currentUser.UserId = pharmacistId;
        _fixture.DbContext.ChangeTracker.Clear();

        var approved = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [
                    new DispenseLineInput(
                        world.AlternativeProductId, 10m, world.AlternativeLotId,
                        SubstitutionReasonItemId: world.SubstitutionReasonId),
                ]),
            CancellationToken.None);

        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.FirstError.Message : null);
    }

    // ---- Recall follow-up -------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task GenerateFollowUps_ReachesTheDosesThatAlreadyLeft()
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        var dispensed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(dispensed.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var recallId = await RecallLotAsync(world.LotId, world.ItemId);

        var generated = await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);

        Assert.True(generated.IsSuccess);
        Assert.Equal(1, generated.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        var followUp = await _fixture.DbContext.RecallFollowUps.AsNoTracking().FirstAsync(f => f.ProductRecallId == recallId);

        Assert.Equal(20m, followUp.Quantity);
        Assert.Equal(RecallFollowUpStatus.Pending, followUp.Status);
        Assert.NotNull(followUp.PatientId);
    }

    /// <summary>
    /// The exposure a recall would have missed entirely before HIS-106.
    ///
    /// A line that draws from two lots keeps only the <em>primary</em> one on its own column, so a
    /// recall on the second lot found nothing at all — and a recall on the first claimed the whole
    /// line quantity had been exposed. Neither is something anybody would notice until they tried to
    /// retrieve the stock from a ward.
    /// </summary>
    [RequiresPostgresFact]
    public async Task GenerateFollowUps_ReachesALotThatWasOnlyPartOfTheLine()
    {
        // The first lot holds 20 of the 30 wanted, so the line spreads onto a second lot.
        var world = await BuildWorldAsync(onHandQuantity: 20m);

        var secondLot = StockLot.Create(world.ItemId, "LOT-SECOND", new DateOnly(2028, 6, 30));
        _fixture.DbContext.StockLots.Add(secondLot);
        _fixture.DbContext.StockBalances.Add(
            StockBalance.Create(world.ItemId, world.WarehouseId, null, secondLot.Id, StockStatus.Available, 50m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await VerifyAsync(world);

        var dispensed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m)]),
            CancellationToken.None);

        Assert.True(dispensed.IsSuccess, dispensed.IsFailure ? dispensed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync();
        var allocations = await _fixture.DbContext.DispenseLineLotAllocations.AsNoTracking()
            .Where(a => a.DispenseLineId == line.Id).OrderBy(a => a.Rank).ToListAsync();

        Assert.Equal(2, allocations.Count);
        Assert.NotEqual(secondLot.Id, line.StockLotId);

        // Recall the lot the line does NOT carry on its own column.
        var recallId = await RecallLotAsync(secondLot.Id, world.ItemId);

        var generated = await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);

        Assert.True(generated.IsSuccess, generated.IsFailure ? generated.FirstError.Message : null);
        Assert.Equal(1, generated.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        var followUp = await _fixture.DbContext.RecallFollowUps.AsNoTracking().SingleAsync(f => f.ProductRecallId == recallId);

        Assert.Equal(secondLot.Id, followUp.StockLotId);

        // Ten of the thirty came from this lot, and the exposure says ten -- not the whole line.
        Assert.Equal(10m, followUp.Quantity);
        Assert.NotNull(followUp.PatientId);
    }

    [RequiresPostgresFact]
    public async Task GenerateFollowUps_RunTwice_DoesNotDuplicateWork()
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var recallId = await RecallLotAsync(world.LotId, world.ItemId);

        await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);

        Assert.Equal(0, second.Value);
        Assert.Equal(1, await _fixture.DbContext.RecallFollowUps.AsNoTracking().CountAsync());
    }

    [RequiresPostgresFact]
    public async Task Reconciliation_IsNotCompleteUntilEveryFollowUpIsClosed()
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var recallId = await RecallLotAsync(world.LotId, world.ItemId);
        await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var pending = await Reconciliation().Handle(new GetRecallReconciliationQuery(recallId), CancellationToken.None);

        Assert.False(pending.Value.IsReconciled);
        Assert.Equal(1, pending.Value.OpenFollowUps);

        var followUpId = await _fixture.DbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recallId).Select(f => f.Id).FirstAsync();

        var recorded = await RecordFollowUp().Handle(
            new RecordRecallFollowUpCommand(followUpId, RecallFollowUpStatus.Returned, EvidenceReference: "PHRET-0001"),
            CancellationToken.None);

        Assert.True(recorded.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var closed = await Reconciliation().Handle(new GetRecallReconciliationQuery(recallId), CancellationToken.None);

        Assert.True(closed.Value.IsReconciled);
        Assert.Equal(20m, closed.Value.QuantityReturned);
        Assert.Equal(0, closed.Value.OpenFollowUps);
    }

    [RequiresPostgresFact]
    public async Task GenerateFollowUps_ForARecallWithNoLots_IsRefused()
    {
        var world = await BuildWorldAsync();

        var recall = ProductRecall.Create(
            _ => "REC-EMPTY", world.ItemId, RecallSource.Supplier, RecallClassification.ClassII,
            "Test recall", _clock.UtcNow);

        _fixture.DbContext.ProductRecalls.Add(recall);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recall.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Recall.NoLots", result.FirstError.Code);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    // ---- Closure accounting (HIS-158) --------------------------------------------------------------
    //
    // Pharmacy computes QuantityUnaccounted and documents it as "This is what bars closure"; Inventory's
    // CloseProductRecallCommandHandler called recall.Close(...), a LIFECYCLE guard, and never asked. So a
    // closed recall could sit alongside its own open follow-ups: two true records contradicting each
    // other, one saying the recall had run its course while doses were still unchased.

    [RequiresPostgresFact]
    public async Task ClosingARecallWithDosesStillUnaccountedFor_IsRefused()
    {
        var (recallId, _) = await RecallWithOneUnchasedFollowUpAsync();

        var result = await CloseRecall().Handle(
            new CloseProductRecallCommand(recallId, "Manufacturer notified."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Recall.UnaccountedDoses", result.FirstError.Code);

        // The refusal must leave the recall open, or a "failed" closure would still have closed it.
        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking().SingleAsync(r => r.Id == recallId);
        Assert.NotEqual(ProductRecallStatus.Closed, recall.Status);
    }

    [RequiresPostgresFact]
    public async Task ClosingARecallWithAnOverride_IsAllowed_AndRecordsWhoWhenAndWhy()
    {
        // Closure is sometimes a judgement call -- a ward that has physically gone, a patient who cannot
        // be reached -- and the answer to a judgement call is to record it, not to forbid it and have it
        // taken by editing the database instead.
        var (recallId, quantity) = await RecallWithOneUnchasedFollowUpAsync();

        var result = await CloseRecall().Handle(
            new CloseProductRecallCommand(recallId, "Manufacturer notified.", "Ward closed; stock destroyed on site."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking().SingleAsync(r => r.Id == recallId);
        Assert.Equal(ProductRecallStatus.Closed, recall.Status);

        Assert.Contains("OVERRIDE by", recall.ClosureNote);
        Assert.Contains("Ward closed; stock destroyed on site.", recall.ClosureNote);

        // The outstanding quantity is in the note, because "closed early" means nothing without it.
        Assert.Contains(quantity.ToString(System.Globalization.CultureInfo.InvariantCulture), recall.ClosureNote);

        // And the original note survives rather than being replaced -- both are things a later reader needs.
        Assert.Contains("Manufacturer notified.", recall.ClosureNote);
    }

    [RequiresPostgresFact]
    public async Task ClosingAFullyAccountedRecall_IsUnchanged()
    {
        // The case that must not have become harder: every dose accounted for, so no override is needed.
        var (recallId, _) = await RecallWithOneUnchasedFollowUpAsync(settle: true);

        var result = await CloseRecall().Handle(
            new CloseProductRecallCommand(recallId, "All affected units returned."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking().SingleAsync(r => r.Id == recallId);
        Assert.Equal(ProductRecallStatus.Closed, recall.Status);
        Assert.DoesNotContain("OVERRIDE", recall.ClosureNote ?? string.Empty);
    }

    private CloseProductRecallCommandHandler CloseRecall() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _currentUser,
            new RecallReconciliationReader(_fixture.DbContext));

    /// <summary>
    /// A recall with one real, persisted follow-up against a dispensed lot — the same route the pipeline
    /// tests above use, because a RecallFollowUp has real foreign keys and cannot be conjured.
    /// </summary>
    private async Task<(Guid RecallId, decimal Quantity)> RecallWithOneUnchasedFollowUpAsync(bool settle = false)
    {
        var world = await BuildWorldAsync();
        await VerifyAsync(world);

        const decimal Dispensed = 20m;

        var dispensed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, Dispensed, world.LotId)]),
            CancellationToken.None);

        Assert.True(dispensed.IsSuccess, dispensed.IsFailure ? dispensed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var recallId = await RecallLotAsync(world.LotId, world.ItemId);

        var generated = await GenerateFollowUps().Handle(new GenerateRecallFollowUpsCommand(recallId), CancellationToken.None);
        Assert.True(generated.IsSuccess, generated.IsFailure ? generated.FirstError.Message : null);
        Assert.Equal(1, generated.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        if (settle)
        {
            var followUpId = await _fixture.DbContext.RecallFollowUps.AsNoTracking()
                .Where(f => f.ProductRecallId == recallId).Select(f => f.Id).SingleAsync();

            var recorded = await RecordFollowUp().Handle(
                new RecordRecallFollowUpCommand(
                    followUpId, RecallFollowUpStatus.Returned, null, "GRN-RETURN-1", "Returned in full.", Dispensed),
                CancellationToken.None);

            Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        return (recallId, Dispensed);
    }

    private async Task<Guid> RecallLotAsync(Guid stockLotId, Guid itemId)
    {
        var recall = ProductRecall.Create(
            _ => "REC-0001", itemId, RecallSource.Supplier, RecallClassification.ClassI,
            "Particulate matter found in the batch", _clock.UtcNow);

        recall.Activate(_currentUser.UserId, _clock.UtcNow);
        recall.RecordAffectedLot(stockLotId, "LOT-A", 100m);

        _fixture.DbContext.ProductRecalls.Add(recall);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return recall.Id;
    }

    private async Task VerifyAsync(World world)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<World> BuildWorldAsync(
        decimal onHandQuantity = 200m,
        bool withAlternative = true,
        bool alternativeRequiresApproval = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var shortageCatalog = ClinicalCatalog.Create("reason-medication-shortage", "Shortage Reasons", null, null, isSystem: true);
        var substitutionCatalog = ClinicalCatalog.Create(
            "reason-medication-substitution", "Substitution Reasons", null, null, isSystem: true);

        _fixture.DbContext.ClinicalCatalogs.AddRange(shortageCatalog, substitutionCatalog);

        var shortageReason = ClinicalCatalogItem.Create(shortageCatalog.Id, "SUPPLY-INTERRUPTION", "Supply interruption");
        var substitutionReason = ClinicalCatalogItem.Create(substitutionCatalog.Id, "SHORTAGE", "Ordered medication is short");

        _fixture.DbContext.ClinicalCatalogItems.AddRange(shortageReason, substitutionReason);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create(
            "prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));

        _fixture.DbContext.AppUsers.AddRange(pharmacist, prescriber);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        var alternativeConcept = MedicationConcept.Create(
            "AMPI-500", "Ampicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);

        _fixture.DbContext.MedicationConcepts.AddRange(concept, alternativeConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        var alternativeItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-2");
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        var alternativeProduct = MedicationProduct.Create(
            alternativeConcept.Id, "AMPI-A", "Penbritin", alternativeItem.Id, 20m);

        _fixture.DbContext.MedicationProducts.AddRange(product, alternativeProduct);

        if (withAlternative)
        {
            _fixture.DbContext.MedicationAlternatives.Add(MedicationAlternative.Create(
                concept.Id, alternativeConcept.Id, MedicationAlternativeType.ShortageSubstitute,
                rank: 1, requiresPrescriberApproval: alternativeRequiresApproval));
        }

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        var alternativeLot = StockLot.Create(alternativeItem.Id, "LOT-B", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.AddRange(lot, alternativeLot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.AddRange(
            StockBalance.Create(item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, onHandQuantity),
            StockBalance.Create(alternativeItem.Id, warehouse.Id, null, alternativeLot.Id, StockStatus.Available, onHandQuantity));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), prescriber.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        pharmacyOrder.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(pharmacyOrder);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            pharmacyOrder.Id, concept.Id, alternativeConcept.Id, product.Id, alternativeProduct.Id,
            item.Id, warehouse.Id, location.Id, lot.Id, alternativeLot.Id,
            shortageReason.Id, substitutionReason.Id, prescriber.Id);
    }

    private sealed record World(
        Guid OrderId,
        Guid ConceptId,
        Guid AlternativeConceptId,
        Guid ProductId,
        Guid AlternativeProductId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid LotId,
        Guid AlternativeLotId,
        Guid ShortageReasonId,
        Guid SubstitutionReasonId,
        Guid PrescriberId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
