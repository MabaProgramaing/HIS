using GreenLand.Application.Features.Inventory.Quotations;
using GreenLand.Application.Features.Inventory.Rfqs;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Rfqs;

/// <summary>
/// Spec §6.3 / §6.4 (P52): an RFQ amendment versions the request so a quotation stays bound to what
/// it answered; an expired quotation cannot be awarded without an authorized exception; lines are
/// awarded individually so sourcing can be split, and the losing lines are explicitly declined.
/// </summary>
public class RfqAndQuotationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _itemA;
    private readonly Guid _itemB;
    private readonly Guid _uomId;
    private readonly Guid _supplierX;
    private readonly Guid _supplierY;

    public RfqAndQuotationTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITM-A", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITM-B", "Item B", category.Id, uom.Id);
        var supplierX = Supplier.Create("SUP-X", "Supplier X");
        var supplierY = Supplier.Create("SUP-Y", "Supplier Y");
        _fixture.DbContext.AddRange(category, uom, itemA, itemB, supplierX, supplierY);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemA = itemA.Id;
        _itemB = itemB.Id;
        _uomId = uom.Id;
        _supplierX = supplierX.Id;
        _supplierY = supplierY.Id;
    }

    private CreateRfqCommandHandler CreateRfqHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private CaptureSupplierQuotationCommandHandler CaptureHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private AwardQuotationLinesCommandHandler AwardHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private async Task<Guid> CreateAndSendRfqAsync()
    {
        var created = await CreateRfqHandler().Handle(
            new CreateRfqCommand(null, null, "Quarterly consumables",
                [
                    new RfqLineInput(_itemA, 100m, _uomId, null, null),
                    new RfqLineInput(_itemB, 50m, _uomId, null, null),
                ],
                [_supplierX, _supplierY]),
            CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var sent = await new SendRfqCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SendRfqCommand(created.Value), CancellationToken.None);
        Assert.True(sent.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    private async Task<List<RfqLine>> RfqLinesAsync(Guid rfqId) =>
        await _fixture.DbContext.RfqLines.AsNoTracking().Where(l => l.RequestForQuotationId == rfqId)
            .OrderBy(l => l.Id).ToListAsync();

    /// <summary>
    /// Looks the RFQ line up by item rather than by position: both lines are created in the same
    /// tick, so their time-ordered GUIDs do not reliably preserve insertion order.
    /// </summary>
    private async Task<RfqLine> RfqLineForAsync(Guid rfqId, Guid itemId) =>
        (await RfqLinesAsync(rfqId)).Single(l => l.ItemId == itemId);

    private async Task<Guid> CaptureQuotationAsync(
        Guid rfqId, Guid supplierId, decimal priceA, decimal priceB, DateOnly? validUntil)
    {
        var lineA = await RfqLineForAsync(rfqId, _itemA);
        var lineB = await RfqLineForAsync(rfqId, _itemB);
        var result = await CaptureHandler().Handle(
            new CaptureSupplierQuotationCommand(
                rfqId, supplierId, "USD", null, validUntil, 7, null, null, null, null, null,
                [
                    new CaptureQuotationLineInput(lineA.Id, lineA.ItemId, lineA.Quantity, priceA, true, null),
                    new CaptureQuotationLineInput(lineB.Id, lineB.ItemId, lineB.Quantity, priceB, true, null),
                ]),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task AmendingASentRfq_BumpsTheVersion_AndMarksEarlierQuotationsStale()
    {
        var rfqId = await CreateAndSendRfqAsync();
        var quotationId = await CaptureQuotationAsync(rfqId, _supplierX, 10m, 20m, null);

        var amend = await new AmendRfqCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AmendRfqCommand(rfqId, null, "Revised delivery window"), CancellationToken.None);
        Assert.True(amend.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var rfqVersion = await _fixture.DbContext.RequestsForQuotation.Where(r => r.Id == rfqId)
            .Select(r => r.Version).SingleAsync();
        Assert.Equal(2, rfqVersion);

        var dto = await new GetSupplierQuotationByIdQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetSupplierQuotationByIdQuery(quotationId), CancellationToken.None);
        Assert.True(dto.IsSuccess);
        Assert.Equal(1, dto.Value.RfqVersion);
        Assert.True(dto.Value.IsStaleVersion);
    }

    [Fact]
    public async Task AwardingAnExpiredQuotation_IsRejectedWithoutTheOverridePermission()
    {
        var rfqId = await CreateAndSendRfqAsync();
        var expiredYesterday = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(-1);
        var quotationId = await CaptureQuotationAsync(rfqId, _supplierX, 10m, 20m, expiredYesterday);

        var lineId = await _fixture.DbContext.SupplierQuotationLines.AsNoTracking()
            .Where(l => l.SupplierQuotationId == quotationId).OrderBy(l => l.Id).Select(l => l.Id).FirstAsync();

        // Without asking for the exception at all: the domain guard refuses.
        var plain = await AwardHandler().Handle(
            new AwardQuotationLinesCommand(quotationId, [new AwardQuotationLineInput(lineId, "cheapest")], null),
            CancellationToken.None);
        Assert.True(plain.IsFailure);
        Assert.Equal("Quotation.CannotAward", plain.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // Asking for the exception without holding the grant: refused as forbidden.
        _currentUser.GrantedPermissions = ["inventory:quotations:award"];
        var withoutGrant = await AwardHandler().Handle(
            new AwardQuotationLinesCommand(quotationId, [new AwardQuotationLineInput(lineId, "cheapest")], null, AllowExpired: true),
            CancellationToken.None);
        Assert.True(withoutGrant.IsFailure);
        Assert.Equal("Quotation.ExpiredOverrideNotPermitted", withoutGrant.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // With the grant: allowed, and the rationale is retained.
        _currentUser.GrantedPermissions = ["inventory:quotations:award", "inventory:quotations:award-expired"];
        var withGrant = await AwardHandler().Handle(
            new AwardQuotationLinesCommand(quotationId, [new AwardQuotationLineInput(lineId, "authorized exception")], null, AllowExpired: true),
            CancellationToken.None);
        Assert.True(withGrant.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await _fixture.DbContext.SupplierQuotationLines.AsNoTracking().SingleAsync(l => l.Id == lineId);
        Assert.Equal(QuotationLineAwardState.Awarded, line.AwardState);
        Assert.Equal("authorized exception", line.AwardRationale);
    }

    [Fact]
    public async Task SplitAward_AwardsOneLinePerSupplier_AndDeclinesTheLosingLines()
    {
        var rfqId = await CreateAndSendRfqAsync();
        // X is cheaper on item A, Y is cheaper on item B.
        var quotationX = await CaptureQuotationAsync(rfqId, _supplierX, 10m, 30m, null);
        var quotationY = await CaptureQuotationAsync(rfqId, _supplierY, 15m, 20m, null);

        var lineAonX = await LineFor(quotationX, (await RfqLineForAsync(rfqId, _itemA)).Id);
        var lineBonY = await LineFor(quotationY, (await RfqLineForAsync(rfqId, _itemB)).Id);

        Assert.True((await AwardHandler().Handle(
            new AwardQuotationLinesCommand(quotationX, [new AwardQuotationLineInput(lineAonX, "best price")], "higher price"),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await AwardHandler().Handle(
            new AwardQuotationLinesCommand(quotationY, [new AwardQuotationLineInput(lineBonY, "best price")], "higher price"),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Each supplier won exactly one line and explicitly lost the other, with a reason.
        var all = await _fixture.DbContext.SupplierQuotationLines.AsNoTracking().ToListAsync();
        Assert.Equal(2, all.Count(l => l.AwardState == QuotationLineAwardState.Awarded));
        Assert.Equal(2, all.Count(l => l.AwardState == QuotationLineAwardState.NotAwarded));
        Assert.All(all.Where(l => l.AwardState == QuotationLineAwardState.NotAwarded),
            l => Assert.Equal("higher price", l.AwardRationale));

        // Both quotations ended partially awarded, and the RFQ is Awarded.
        var statuses = await _fixture.DbContext.SupplierQuotations.AsNoTracking().Select(q => q.Status).ToListAsync();
        Assert.All(statuses, s => Assert.Equal(SupplierQuotationStatus.PartiallyAwarded, s));

        var rfqStatus = await _fixture.DbContext.RequestsForQuotation.Where(r => r.Id == rfqId).Select(r => r.Status).SingleAsync();
        Assert.Equal(RfqStatus.Awarded, rfqStatus);
    }

    [Fact]
    public async Task CapturingAQuotationFromAnUninvitedSupplier_IsRejected()
    {
        var rfqId = await CreateAndSendRfqAsync();
        var outsider = Supplier.Create("SUP-Z", "Supplier Z");
        _fixture.DbContext.Suppliers.Add(outsider);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await RfqLinesAsync(rfqId);
        var result = await CaptureHandler().Handle(
            new CaptureSupplierQuotationCommand(
                rfqId, outsider.Id, "USD", null, null, null, null, null, null, null, null,
                [new CaptureQuotationLineInput(lines[0].Id, lines[0].ItemId, lines[0].Quantity, 9m, true, null)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Quotation.SupplierNotInvited", result.FirstError.Code);
    }

    [Fact]
    public async Task Comparison_ReturnsOneRowPerRfqLineWithEveryQuotedOffer()
    {
        var rfqId = await CreateAndSendRfqAsync();
        await CaptureQuotationAsync(rfqId, _supplierX, 10m, 30m, null);
        await CaptureQuotationAsync(rfqId, _supplierY, 15m, 20m, null);

        var result = await new GetQuotationComparisonQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetQuotationComparisonQuery(rfqId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Rows.Count);
        Assert.All(result.Value.Rows, row => Assert.Equal(2, row.Offers.Count));

        var itemARow = result.Value.Rows.Single(r => r.ItemId == _itemA);
        Assert.Equal(10m, itemARow.Offers.Min(o => o.UnitPrice));
        // No purchase-order expected-delivery date exists yet, so no reliability rate is invented.
        Assert.All(itemARow.Offers, o => Assert.Null(o.OnTimeDeliveryRate));
    }

    private async Task<Guid> LineFor(Guid quotationId, Guid rfqLineId) =>
        await _fixture.DbContext.SupplierQuotationLines.AsNoTracking()
            .Where(l => l.SupplierQuotationId == quotationId && l.RfqLineId == rfqLineId)
            .Select(l => l.Id).SingleAsync();

    public void Dispose() => _fixture.Dispose();
}
