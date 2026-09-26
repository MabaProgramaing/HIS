using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Consignment;

/// <summary>
/// An agreement's <b>term</b>, not just its status, decides whether it can take stock (HIS-211).
///
/// <para>
/// <b>Why status alone was never enough.</b> <c>ConsignmentAgreementStatus.Expired</c> exists and
/// <b>nothing writes it</b> — its only two occurrences in the codebase are reads, in <c>AddLine</c> and
/// <c>RemoveLine</c>, so those guards can only ever trip on <c>Terminated</c>. There is no <c>Expire()</c>
/// transition on the entity at all, and <c>Activate</c> accepts only <c>Draft</c> or <c>Suspended</c>. <b>An
/// agreement past its <c>EffectiveTo</c> therefore stays <c>Active</c> for ever.</b>
/// </para>
///
/// <para>
/// <b>And the correct predicate was already written.</b> <c>AcceptsDeliveriesOn(DateOnly)</c> —
/// <c>Status == Active &amp;&amp; date &gt;= EffectiveFrom &amp;&amp; (EffectiveTo is null || date &lt;=
/// EffectiveTo)</c>, documented <i>"True when the agreement can take new consigned deliveries on the given
/// date"</i> — had <b>zero callers in <c>src</c> and <c>tests</c></b>. Two places answered the same question
/// on status alone: the consign-stock path, so supplier-owned stock could be accepted onto the hospital's
/// shelves under a contract that had ended; and the VMI replenishment report, which proposed ordering
/// against ended agreements.
/// </para>
///
/// <para>
/// <b>What this deliberately does not do</b> is add an <c>Expire()</c> transition or a sweep. With both
/// reads date-bounded, the stored <c>Expired</c> member stays an unused vestige, which is harmless — and
/// introducing a second source of truth for "has the term ended" is the very failure this task exists to
/// prevent.
/// </para>
///
/// <para>
/// A fixed clock throughout, unlike <c>ConsignmentTests</c> next door: that file uses
/// <c>FakeDateTimeProvider</c>, which returns the <i>real</i> current time, and a boundary test written
/// against the real date is a test that changes its own meaning every day.
/// </para>
/// </summary>
public class ConsignmentTermTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly DateOnly Today = new(2026, 6, 15);
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public ConsignmentTermTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
    }

    private MarkLotConsignedCommandHandler ConsignLotHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private GetConsignmentReplenishmentQueryHandler ReplenishmentHandler() =>
        new(_fixture.DbContext, _clock);

    /// <summary>
    /// An <b>Active</b> agreement with the given term. Activation is the real command, so the status this
    /// asserts against is the one the estate actually produces.
    /// </summary>
    private async Task<Guid> ActiveAgreementAsync(
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        ConsignmentModel model = ConsignmentModel.Consignment,
        decimal? reorderPoint = null,
        decimal? targetQuantity = null)
    {
        var created = await new CreateConsignmentAgreementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(
                new CreateConsignmentAgreementCommand(
                    _supplierId, _warehouseId, model, effectiveFrom, effectiveTo, SettlementDays: 30),
                CancellationToken.None);

        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await new AddConsignmentLineCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new AddConsignmentLineCommand(created.Value, _itemId, 25m, "JOD", targetQuantity, reorderPoint),
                CancellationToken.None);

        Assert.True(line.IsSuccess, line.IsFailure ? line.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var activated = await new ActivateConsignmentAgreementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ActivateConsignmentAgreementCommand(created.Value), CancellationToken.None);

        Assert.True(activated.IsSuccess, activated.IsFailure ? activated.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // The state the whole task is about: still Active, whatever its term says.
        Assert.Equal(
            ConsignmentAgreementStatus.Active,
            _fixture.DbContext.ConsignmentAgreements.Single(a => a.Id == created.Value).Status);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    private async Task<Guid> ReceiveLotAsync(string lotNumber, decimal quantity)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity,
            lotNumber: lotNumber, stockLotId: lot.Id, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        return lot.Id;
    }

    private async Task<Result> ConsignAsync(Guid agreementId, string lotNumber = "LOT-A")
    {
        var lotId = await ReceiveLotAsync(lotNumber, 10m);

        return await ConsignLotHandler().Handle(
            new MarkLotConsignedCommand(lotId, agreementId), CancellationToken.None);
    }

    // ---- (a) the defect ------------------------------------------------------------------------------

    [Fact]
    public async Task ConsigningUnderAnAgreementWhoseTermHasEnded_IsRefused()
    {
        // The agreement is still Active -- ActiveAgreementAsync asserts that -- and its term ended
        // yesterday. Before this task the status check passed and the stock became the supplier's property
        // under a contract that no longer existed.
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: Today.AddDays(-1));

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.OutsideTerm", result.FirstError.Code);

        // The message names the end date, so the storekeeper is told what to do about it rather than only
        // that the answer is no.
        Assert.Contains("2026-06-14", result.FirstError.Message);
        Assert.Contains("2026-06-15", result.FirstError.Message);
    }

    [Fact]
    public async Task ConsigningBeforeTheTermStarts_IsRefusedByTheSamePredicate()
    {
        // The other end of the same window, and the reason the predicate is a range rather than an end
        // date. An agreement signed for next quarter is Active the moment it is activated.
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: Today.AddDays(1), effectiveTo: Today.AddDays(100));

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.OutsideTerm", result.FirstError.Code);
    }

    [Fact]
    public async Task ASuspendedOrTerminatedAgreement_StillSaysSoSpecifically()
    {
        // Both checks are kept, in order, and this is why: a terminated agreement and an expired one are
        // different problems with different remedies. Folding them into one code would tell the caller less
        // than the estate already told them.
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: Today.AddDays(100));

        var terminated = await new TerminateConsignmentAgreementCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new TerminateConsignmentAgreementCommand(agreementId, "Supplier withdrew"), CancellationToken.None);

        Assert.True(terminated.IsSuccess, terminated.IsFailure ? terminated.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.NotActive", result.FirstError.Code);
    }

    // ---- (b) and (c) the cases that must not regress -------------------------------------------------

    [Fact]
    public async Task AnOpenEndedAgreement_StillAcceptsStock()
    {
        // EffectiveTo == null is the common case and the one a careless date bound breaks.
        var agreementId = await ActiveAgreementAsync(effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: null);

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(agreementId, _fixture.DbContext.StockLots.Single().ConsignmentAgreementId);
    }

    [Fact]
    public async Task OnTheLastDayOfTheTerm_StockIsStillAccepted()
    {
        // The boundary, and it is inclusive: the predicate reads date <= EffectiveTo, so an agreement is
        // good for the whole of its final day. An off-by-one here would refuse deliveries a day early,
        // every time, on every agreement with an end date.
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: Today);

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    [Fact]
    public async Task OnTheFirstDayOfTheTerm_StockIsAccepted()
    {
        var agreementId = await ActiveAgreementAsync(effectiveFrom: Today, effectiveTo: Today.AddDays(30));

        var result = await ConsignAsync(agreementId);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    // ---- (d) the VMI replenishment report -----------------------------------------------------------

    [Fact]
    public async Task ReplenishmentIgnoresAnAgreementWhoseTermHasEnded()
    {
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: Today.AddDays(-1),
            model: ConsignmentModel.VendorManagedInventory, reorderPoint: 8m, targetQuantity: 20m);

        // Consigned by hand, because the command now refuses it -- which is the point of the test above.
        // The report must exclude the agreement even when its shelf genuinely is below the reorder point.
        var lotId = await ReceiveLotAsync("LOT-A", 5m);
        var lot = _fixture.DbContext.StockLots.Single(l => l.Id == lotId);
        lot.MarkConsigned(agreementId);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReplenishmentHandler().Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task ReplenishmentStillAdvisesOnAnOpenEndedAgreement()
    {
        // The control for the test above: without it, a query that returned nothing at all would pass.
        await ConsignedVmiShelfBelowReorderPointAsync(effectiveTo: null);

        var result = await ReplenishmentHandler().Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, Assert.Single(result.Value).SuggestedQuantity);
    }

    [Fact]
    public async Task ReplenishmentStillAdvisesOnTheLastDayOfTheTerm()
    {
        // The inclusive boundary again, on the query side. This is the one place an inlined copy of
        // AcceptsDeliveriesOn is likely to drift from the method: >= versus >.
        await ConsignedVmiShelfBelowReorderPointAsync(effectiveTo: Today);

        var result = await ReplenishmentHandler().Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, Assert.Single(result.Value).SuggestedQuantity);
    }

    /// <summary>
    /// A VMI agreement with the given term, five units on the shelf against a reorder point of eight and a
    /// target of twenty — so the report has something to say if the agreement is in scope at all. Consigned
    /// on the entity rather than through the command, because the command now refuses an ended term, which
    /// is the point of the tests above.
    /// </summary>
    private async Task ConsignedVmiShelfBelowReorderPointAsync(DateOnly? effectiveTo)
    {
        var agreementId = await ActiveAgreementAsync(
            effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: effectiveTo,
            model: ConsignmentModel.VendorManagedInventory, reorderPoint: 8m, targetQuantity: 20m);

        var lotId = await ReceiveLotAsync("LOT-A", 5m);
        var lot = _fixture.DbContext.StockLots.Single(l => l.Id == lotId);
        lot.MarkConsigned(agreementId);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }
    // ---- (e) the predicate now has a production caller ----------------------------------------------

    [Fact]
    public void TheEntityPredicateAndTheInlinedQueryBoundAgree()
    {
        // The query at GetConsignmentReplenishmentQueryHandler cannot call AcceptsDeliveriesOn -- it is an
        // entity method and EF will not translate it -- so the date bound there is an inlined copy. This is
        // the comparison that keeps the copy honest, over every boundary that matters.
        var agreement = ConsignmentAgreement.Create(
            _ => "CA-1", _supplierId, _warehouseId, ConsignmentModel.VendorManagedInventory,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), settlementDays: 30);
        agreement.AddLine(_itemId, 25m, "JOD");
        agreement.Activate(_clock.UtcNow);

        foreach (var date in new[]
                 {
                     new DateOnly(2026, 5, 31), new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15),
                     new DateOnly(2026, 6, 30), new DateOnly(2026, 7, 1),
                 })
        {
            var byMethod = agreement.AcceptsDeliveriesOn(date);

            var byQueryBound = agreement.Status == ConsignmentAgreementStatus.Active
                               && agreement.EffectiveFrom <= date
                               && (agreement.EffectiveTo == null || agreement.EffectiveTo >= date);

            Assert.Equal(byMethod, byQueryBound);
        }
    }

    public void Dispose() => _fixture.Dispose();
}
