using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.PatientConsumption;
using GreenLand.Application.Features.Inventory.PatientConsumption.Commands.RecordClinicalConsumption;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.PatientConsumption;

using PatientConsumptionEntity = GreenLand.Domain.Entities.Inventory.PatientConsumption;

/// <summary>
/// Covers the spec's "Procedure Consumption" and "Duplicate Message" scenarios, the controlled-batch
/// gate on pharmacy dispenses, the reverse flow's return-eligibility rule, and the trace chain in
/// both directions.
/// </summary>
public class PatientConsumptionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero));

    private readonly Guid _itemId;
    private readonly Guid _wardWarehouseId;
    private static readonly Guid PatientId = Guid.NewGuid();

    public PatientConsumptionTests()
    {
        var category = ItemCategory.Create("MED", "Medication");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var ward = Warehouse.Create("WARD", "Ward Store");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(ward);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _wardWarehouseId = ward.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private FakeInboxGuard InboxGuard { get; } = new();

    private RecordPatientConsumptionCommandHandler ClinicalHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _clock, InboxGuard);

    private RecordPharmacyDispenseConsumptionCommandHandler PharmacyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _clock, InboxGuard);

    private ReversePatientConsumptionCommandHandler ReverseHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, InboxGuard);

    /// <summary>The endpoint's command: the inner handlers, invoked directly, inside the one pipeline transaction.</summary>
    private RecordClinicalConsumptionCommandHandler EndpointHandler() =>
        new(ClinicalHandler(), PharmacyHandler(), NullLogger<RecordClinicalConsumptionCommandHandler>.Instance);

    private ClinicalConsumptionMessage Message(string messageId, string sourceSystem, Guid lotId, decimal quantity = 2m) =>
        new(messageId, sourceSystem, _itemId, quantity, _wardWarehouseId, _clock.UtcNow, StockLotId: lotId, PatientId: PatientId);

    private async Task<StockLot> StockOnHandAsync(
        decimal quantity, string lotNumber = "LOT-A", DateOnly? expiryDate = null, bool recallBlocked = false)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate ?? new DateOnly(2027, 12, 1));

        if (recallBlocked)
            lot.BlockForRecall();

        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _wardWarehouseId, quantity,
            stockLotId: lot.Id, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        return lot;
    }

    private async Task<decimal> AvailableAsync() =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _wardWarehouseId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

    private RecordConsumptionInput Input(Guid lotId, decimal quantity = 2m) =>
        new(_itemId, quantity, _wardWarehouseId, _clock.UtcNow, StockLotId: lotId, PatientId: PatientId);

    [Fact]
    public async Task RecordConsumption_DeductsStockAndLinksTheClinicalContext()
    {
        var lot = await StockOnHandAsync(10m);

        var result = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-1", Input(lot.Id, 3m)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7m, await AvailableAsync());

        var consumption = await _fixture.DbContext.PatientConsumptions.AsNoTracking().FirstAsync();
        Assert.Equal(PatientId, consumption.PatientId);
        Assert.Equal(lot.Id, consumption.StockLotId);
        Assert.NotNull(consumption.IssueTransactionId);
    }

    [Fact]
    public async Task DuplicateMessage_DeductsOnlyOnce()
    {
        var lot = await StockOnHandAsync(10m);

        var first = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-dup", Input(lot.Id, 3m)), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // At-least-once delivery: the same message arrives again.
        var second = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-dup", Input(lot.Id, 3m)), CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(7m, await AvailableAsync());
        Assert.Equal(1, await _fixture.DbContext.PatientConsumptions.CountAsync());
    }

    [Fact]
    public async Task RecordConsumption_WithoutAMessageId_IsRejected()
    {
        var lot = await StockOnHandAsync(10m);

        var result = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("  ", Input(lot.Id)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.MissingMessageId", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordConsumption_BeyondAvailableStock_IsRejected()
    {
        var lot = await StockOnHandAsync(2m);

        var result = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-2", Input(lot.Id, 5m)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.InsufficientStock", result.FirstError.Code);
        Assert.Equal(2m, await AvailableAsync());
    }

    [Fact]
    public async Task PharmacyDispense_OfARecalledBatch_IsRejectedBeforeAnyDeduction()
    {
        var lot = await StockOnHandAsync(10m, recallBlocked: true);

        var result = await PharmacyHandler().Handle(
            new RecordPharmacyDispenseConsumptionCommand("msg-3", Input(lot.Id, 2m)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.LotRecallBlocked", result.FirstError.Code);

        // Nothing moved: a dispense of recalled stock must fail before it reaches a patient.
        Assert.Equal(10m, await AvailableAsync());
    }

    [Fact]
    public async Task PharmacyDispense_OfAnExpiredBatch_IsRejected()
    {
        var lot = await StockOnHandAsync(10m, expiryDate: new DateOnly(2026, 1, 1));

        var result = await PharmacyHandler().Handle(
            new RecordPharmacyDispenseConsumptionCommand("msg-4", Input(lot.Id, 2m)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.LotExpired", result.FirstError.Code);
        Assert.Equal(10m, await AvailableAsync());
    }

    [Fact]
    public async Task PharmacyDispense_OfAGoodBatch_Succeeds()
    {
        var lot = await StockOnHandAsync(10m);

        var result = await PharmacyHandler().Handle(
            new RecordPharmacyDispenseConsumptionCommand("msg-5", Input(lot.Id, 4m)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6m, await AvailableAsync());

        var consumption = await _fixture.DbContext.PatientConsumptions.AsNoTracking().FirstAsync();
        Assert.Equal(ConsumptionSource.Pharmacy, consumption.Source);
    }

    [Fact]
    public async Task PharmacyDispense_ReplayedMessage_DeductsOnlyOnce()
    {
        var lot = await StockOnHandAsync(10m);

        await PharmacyHandler().Handle(
            new RecordPharmacyDispenseConsumptionCommand("msg-pharm-dup", Input(lot.Id, 4m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await PharmacyHandler().Handle(
            new RecordPharmacyDispenseConsumptionCommand("msg-pharm-dup", Input(lot.Id, 4m)), CancellationToken.None);

        Assert.Equal(6m, await AvailableAsync());
        Assert.Equal(1, await _fixture.DbContext.PatientConsumptions.CountAsync());
    }

    [Fact]
    public async Task Reverse_WithReturnToStock_PutsTheQuantityBack()
    {
        var lot = await StockOnHandAsync(10m);

        var recorded = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-6", Input(lot.Id, 3m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReverseHandler().Handle(
            new ReversePatientConsumptionCommand(recorded.Value, "Unopened, returned to shelf.", ReturnToStock: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await AvailableAsync());

        var consumption = await _fixture.DbContext.PatientConsumptions.AsNoTracking().FirstAsync();
        Assert.Equal(PatientConsumptionStatus.Reversed, consumption.Status);
    }

    [Fact]
    public async Task Reverse_WithoutReturnToStock_LeavesTheStockDeducted()
    {
        var lot = await StockOnHandAsync(10m);

        var recorded = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-7", Input(lot.Id, 3m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReverseHandler().Handle(
            new ReversePatientConsumptionCommand(recorded.Value, "Vial was opened and discarded.", ReturnToStock: false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        // The paperwork reverses; the stock does not come back, because it physically cannot.
        Assert.Equal(7m, await AvailableAsync());

        var consumption = await _fixture.DbContext.PatientConsumptions.AsNoTracking().FirstAsync();
        Assert.Equal(PatientConsumptionStatus.Reversed, consumption.Status);
    }

    [Fact]
    public async Task Reverse_Twice_IsRejected()
    {
        var lot = await StockOnHandAsync(10m);

        var recorded = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-8", Input(lot.Id, 3m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await ReverseHandler().Handle(
            new ReversePatientConsumptionCommand(recorded.Value, "First reversal.", ReturnToStock: false),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await ReverseHandler().Handle(
            new ReversePatientConsumptionCommand(recorded.Value, "Second reversal.", ReturnToStock: false),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("PatientConsumption.AlreadyReversed", second.FirstError.Code);
    }

    [Fact]
    public async Task Reverse_WithoutAReason_IsRejected()
    {
        var lot = await StockOnHandAsync(10m);

        var recorded = await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-9", Input(lot.Id, 3m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReverseHandler().Handle(
            new ReversePatientConsumptionCommand(recorded.Value, "   ", ReturnToStock: false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.InvalidReversal", result.FirstError.Code);
    }

    [Fact]
    public async Task TraceChain_FollowsTheBatchForwardToThePatient()
    {
        var lot = await StockOnHandAsync(10m, "LOT-TRACE");

        await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-10", Input(lot.Id, 3m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetTraceChainQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetTraceChainQuery(LotNumber: "LOT-TRACE"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("LOT-TRACE", result.Value.LotNumber);

        // The question a recall asks: who received this batch?
        Assert.Equal(1, result.Value.AffectedPatientCount);
        Assert.Contains(result.Value.Forward, n => n.Kind == TraceNodeKind.Consumption);
        Assert.Contains(result.Value.Forward, n => n.Kind == TraceNodeKind.Movement);
    }

    [Fact]
    public async Task TraceChain_IncludesTheBatchCreationBackward()
    {
        var lot = await StockOnHandAsync(10m, "LOT-BACK");

        var handler = new GetTraceChainQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetTraceChainQuery(StockLotId: lot.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Backward, n => n.Kind == TraceNodeKind.StockLot);
    }

    [Fact]
    public async Task TraceChain_ByPatient_ResolvesTheBatchTheyReceived()
    {
        var lot = await StockOnHandAsync(10m, "LOT-PATIENT");

        await ClinicalHandler().Handle(
            new RecordPatientConsumptionCommand("msg-11", Input(lot.Id, 2m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetTraceChainQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetTraceChainQuery(PatientId: PatientId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(lot.Id, result.Value.StockLotId);
    }

    [Fact]
    public async Task TraceChain_ForAnUnknownLot_IsNotFound()
    {
        var handler = new GetTraceChainQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetTraceChainQuery(LotNumber: "NOPE"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TraceChain.NotFound", result.FirstError.Code);
    }

    // ---- The endpoint's command --------------------------------------------------------------------

    [Fact]
    public async Task EndpointCommand_RoutesAnEmrMessage_ToTheClinicalPath()
    {
        var lot = await StockOnHandAsync(10m);

        var result = await EndpointHandler().Handle(
            new RecordClinicalConsumptionCommand(Message("msg-emr", "emr", lot.Id, 3m)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7m, await AvailableAsync());

        var consumption = await _fixture.DbContext.PatientConsumptions.AsNoTracking().SingleAsync();
        Assert.Equal(ConsumptionSource.Emr, consumption.Source);
        Assert.Equal("msg-emr", consumption.CorrelationId);
        Assert.Equal(PatientId, consumption.PatientId);
    }

    [Fact]
    public async Task EndpointCommand_RoutesAPharmacyMessage_ThroughTheControlledBatchGate()
    {
        var lot = await StockOnHandAsync(10m, recallBlocked: true);

        var result = await EndpointHandler().Handle(
            new RecordClinicalConsumptionCommand(Message("msg-rx", "Pharmacy", lot.Id)), CancellationToken.None);

        // The stricter path refused it; the EMR path would have posted.
        Assert.True(result.IsFailure);
        Assert.Equal("PatientConsumption.LotRecallBlocked", result.FirstError.Code);
        Assert.Equal(10m, await AvailableAsync());
    }

    [Fact]
    public async Task EndpointCommand_IsIdempotentOnTheMessageId_LikeTheInnerCommands()
    {
        var lot = await StockOnHandAsync(10m);

        var first = await EndpointHandler().Handle(
            new RecordClinicalConsumptionCommand(Message("msg-again", "theatre", lot.Id, 4m)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var second = await EndpointHandler().Handle(
            new RecordClinicalConsumptionCommand(Message("msg-again", "theatre", lot.Id, 4m)), CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(6m, await AvailableAsync());
        Assert.Equal(ConsumptionSource.OperatingRoom,
            (await _fixture.DbContext.PatientConsumptions.AsNoTracking().SingleAsync()).Source);
    }

    [Theory]
    [InlineData("or", ConsumptionSource.OperatingRoom)]
    [InlineData("Theatre", ConsumptionSource.OperatingRoom)]
    [InlineData("laboratory", ConsumptionSource.Laboratory)]
    [InlineData("PHARMACY", ConsumptionSource.Pharmacy)]
    [InlineData("emr", ConsumptionSource.Emr)]
    [InlineData("something-new", ConsumptionSource.Emr)]
    public void EndpointCommand_ReadsTheSourceSystem_CaseInsensitively(string sourceSystem, ConsumptionSource expected) =>
        Assert.Equal(expected, RecordClinicalConsumptionCommandHandler.ResolveSource(sourceSystem));

    /// <summary>
    /// Gated and validated by the pipeline, not by hand: the permission is the one the inner commands
    /// carry, and a message with no id, no quantity or nowhere to deduct from never reaches a handler.
    /// </summary>
    [Fact]
    public void EndpointCommand_CarriesTheConsumePermission_AndIsAudited()
    {
        var command = new RecordClinicalConsumptionCommand(Message("msg-1", "emr", Guid.NewGuid()));

        Assert.Equal("inventory:integration:consume", command.PermissionCode);
        Assert.Equal("PatientConsumption", command.EntityName);
    }

    [Fact]
    public void EndpointCommand_Validator_RefusesAMessageItCannotApply()
    {
        var validator = new RecordClinicalConsumptionCommandValidator();
        var good = Message("msg-1", "emr", Guid.NewGuid(), 1m);

        Assert.True(validator.Validate(new RecordClinicalConsumptionCommand(good)).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { MessageId = "  " })).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { SourceSystem = "" })).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { Quantity = 0m })).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { ItemId = Guid.Empty })).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { SourceWarehouseId = Guid.Empty })).IsValid);
        Assert.False(validator.Validate(new RecordClinicalConsumptionCommand(good with { PatientId = Guid.Empty })).IsValid);
    }

    /// <summary>
    /// HIS-046: the EMR / theatre path used to check only the available balance; recall and expiry were
    /// pharmacy's rule alone. A batch that must not reach a patient must not, whichever system says so.
    /// </summary>
    [Fact]
    public async Task ClinicalConsumption_OfAnExpiredOrRecalledBatch_IsRejectedLikeAPharmacyDispense()
    {
        var expired = await StockOnHandAsync(10m, lotNumber: "LOT-EXP", expiryDate: new DateOnly(2026, 1, 1));
        var recalled = await StockOnHandAsync(10m, lotNumber: "LOT-REC", recallBlocked: true);

        var expiredResult = await ClinicalHandler().Handle(new RecordPatientConsumptionCommand("msg-exp", Input(expired.Id, 2m)), CancellationToken.None);
        var recalledResult = await ClinicalHandler().Handle(new RecordPatientConsumptionCommand("msg-rec", Input(recalled.Id, 2m)), CancellationToken.None);
        var unknownResult = await ClinicalHandler().Handle(new RecordPatientConsumptionCommand("msg-unk", Input(Guid.NewGuid(), 2m)), CancellationToken.None);

        Assert.Equal("PatientConsumption.LotExpired", expiredResult.FirstError.Code);
        Assert.Equal("PatientConsumption.LotRecallBlocked", recalledResult.FirstError.Code);
        Assert.Equal("PatientConsumption.UnknownLot", unknownResult.FirstError.Code);
        Assert.Equal(20m, await AvailableAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
