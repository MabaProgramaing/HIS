using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Procurement;
using GreenLand.Application.Features.Inventory.Quotations;
using GreenLand.Application.Features.Inventory.Rfqs;
using GreenLand.Application.Features.Inventory.SupplierPerformance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Rfqs;

/// <summary>
/// The procurement wizard's comparison (HIS-068): one request folds the award grid, the catalogue's
/// last price and minimum order, and the scorecard into cells and columns; the best price in a row
/// is marked and the row's supplier recommended on price alone; a supplier the caller may not rate
/// leaves the hints null, not zero. The supplier step's hints put those who list the items first.
/// </summary>
public class QuoteComparisonTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _itemA;
    private readonly Guid _itemB;
    private readonly Guid _uomId;
    private readonly Guid _supplierX;
    private readonly Guid _supplierY;

    public QuoteComparisonTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITM-A", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITM-B", "Item B", category.Id, uom.Id);
        var supplierX = Supplier.Create("SUP-X", "Supplier X");
        var supplierY = Supplier.Create("SUP-Y", "Supplier Y");
        _fixture.DbContext.AddRange(category, uom, itemA, itemB, supplierX, supplierY);
        _fixture.DbContext.SaveChanges();

        // X lists item A at 12 (last price) with an MOQ of 200 -- more than the RFQ asks for.
        _fixture.DbContext.SupplierItems.Add(SupplierItem.Create(
            supplierX.Id, itemA.Id, leadTimeDays: 5, minimumOrderQuantity: 200m, lastPrice: 12m, currency: "USD",
            lastPriceEffectiveDate: new DateOnly(2026, 5, 1), isPreferred: true));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemA = itemA.Id;
        _itemB = itemB.Id;
        _uomId = uom.Id;
        _supplierX = supplierX.Id;
        _supplierY = supplierY.Id;
    }

    [Fact]
    public async Task Comparison_MarksTheBestPrice_RecommendsOnPrice_AndJudgesAgainstTheCatalogue()
    {
        var rfqId = await CreateAndSendRfqAsync();
        await CaptureQuotationAsync(rfqId, _supplierX, priceA: 10m, priceB: 30m);
        await CaptureQuotationAsync(rfqId, _supplierY, priceA: 15m, priceB: 20m);

        var result = await new GetQuoteComparisonQueryHandler(_fixture.DbContext, _clock, Sender(scorecardAllowed: true))
            .Handle(new GetQuoteComparisonQuery(rfqId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var dto = result.Value;
        Assert.False(dto.ScorecardUnavailable);
        Assert.Equal(75m, dto.Suppliers.Single(x => x.SupplierId == _supplierX).OnTimeDeliveryPercent);
        Assert.Equal("A", dto.Suppliers.Single(x => x.SupplierId == _supplierX).Grade);
        Assert.Null(dto.Suppliers.Single(x => x.SupplierId == _supplierY).Grade);
        Assert.Equal(["Supplier X", "Supplier Y"], dto.Suppliers.Select(s => s.SupplierName));
        Assert.Equal(100m * 10m + 50m * 30m, dto.Suppliers.Single(s => s.SupplierId == _supplierX).QuotedTotal);

        var rowA = dto.Rows.Single(r => r.ItemId == _itemA);
        Assert.Equal(_supplierX, rowA.RecommendedSupplierId);
        var cellXA = rowA.Cells.Single(c => c.SupplierId == _supplierX);
        Assert.True(cellXA.IsBestPrice);
        Assert.Equal(12m, cellXA.LastPrice);
        Assert.Equal(-16.7m, cellXA.ChangeFromLastPricePercent); // 10 against 12
        Assert.Equal(200m, cellXA.MinimumOrderQuantity);
        Assert.False(cellXA.MeetsMinimumOrder); // the RFQ asks for 100
        var cellYA = rowA.Cells.Single(c => c.SupplierId == _supplierY);
        Assert.False(cellYA.IsBestPrice);
        Assert.Null(cellYA.LastPrice);
        Assert.True(cellYA.MeetsMinimumOrder);

        var rowB = dto.Rows.Single(r => r.ItemId == _itemB);
        Assert.Equal(_supplierY, rowB.RecommendedSupplierId);
        Assert.True(rowB.Cells.Single(c => c.SupplierId == _supplierY).IsBestPrice);
    }

    [Fact]
    public async Task Comparison_WithoutTheScorecardPermission_LeavesHintsNull_NotZero()
    {
        var rfqId = await CreateAndSendRfqAsync();
        await CaptureQuotationAsync(rfqId, _supplierX, 10m, 30m);

        var dto = (await new GetQuoteComparisonQueryHandler(_fixture.DbContext, _clock, Sender(scorecardAllowed: false))
            .Handle(new GetQuoteComparisonQuery(rfqId), CancellationToken.None)).Value;

        Assert.True(dto.ScorecardUnavailable);
        Assert.All(dto.Suppliers, s => Assert.Null(s.OnTimeDeliveryPercent));
        Assert.All(dto.Suppliers, s => Assert.Null(s.Grade));
        Assert.Equal(_supplierX, dto.Rows.Single(r => r.ItemId == _itemA).RecommendedSupplierId); // price still judged
    }

    [Fact]
    public async Task SupplierHints_PutSuppliersWhoListTheItemsFirst_WithTheirCatalogue()
    {
        var hints = (await new GetProcurementSupplierHintsQueryHandler(_fixture.DbContext, _clock, Sender(scorecardAllowed: true))
            .Handle(new GetProcurementSupplierHintsQuery([_itemA, _itemB]), CancellationToken.None)).Value;

        Assert.Equal(["SUP-X", "SUP-Y"], hints.Select(h => h.SupplierCode));
        var x = hints[0];
        var entry = Assert.Single(x.Catalogue);
        Assert.Equal(_itemA, entry.ItemId);
        Assert.Equal(5, entry.LeadTimeDays);
        Assert.Equal(12m, entry.LastPrice);
        Assert.True(entry.IsPreferred);
        Assert.Equal("A", x.Grade);
        Assert.Empty(hints[1].Catalogue);
        Assert.Null(hints[1].Grade);
    }

    // ---- Helpers --------------------------------------------------------------------------------

    private async Task<Guid> CreateAndSendRfqAsync()
    {
        var created = await new CreateRfqCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator).Handle(
            new CreateRfqCommand(null, null, "Wizard", [new RfqLineInput(_itemA, 100m, _uomId, null, null), new RfqLineInput(_itemB, 50m, _uomId, null, null)], [_supplierX, _supplierY]),
            CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        var sent = await new SendRfqCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(new SendRfqCommand(created.Value), CancellationToken.None);
        Assert.True(sent.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private async Task CaptureQuotationAsync(Guid rfqId, Guid supplierId, decimal priceA, decimal priceB)
    {
        var lines = await _fixture.DbContext.RfqLines.AsNoTracking().Where(l => l.RequestForQuotationId == rfqId).ToListAsync();
        var lineA = lines.Single(l => l.ItemId == _itemA);
        var lineB = lines.Single(l => l.ItemId == _itemB);
        var result = await new CaptureSupplierQuotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator).Handle(
            new CaptureSupplierQuotationCommand(
                rfqId, supplierId, "USD", null, null, 7, null, null, null, null, null,
                [
                    new CaptureQuotationLineInput(lineA.Id, lineA.ItemId, lineA.Quantity, priceA, true, null),
                    new CaptureQuotationLineInput(lineB.Id, lineB.ItemId, lineB.Quantity, priceB, true, null),
                ]),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.FirstError.Message);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Routes the grid and the scorecard to their real handlers; the scorecard can be made to refuse, as authorization would.</summary>
    private ISender Sender(bool scorecardAllowed) => new RoutingSender(async request => request switch
    {
        GetQuotationComparisonQuery q => await new GetQuotationComparisonQueryHandler(_fixture.DbContext, _clock).Handle(q, CancellationToken.None),
        // The real scorecard compares timestamps in SQL (Postgres only); what the wizard folds is its
        // shape, so a rated X and an unrated Y stand in for it here.
        GetSupplierScorecardsQuery s => scorecardAllowed
            ? Result.Success(new SupplierScorecardReportDto(s.PeriodStart, s.PeriodEnd, 1, 1,
            [
                new SupplierPeriodScorecardDto(_supplierX, "SUP-X", "Supplier X", null, 4, 4, 3, 1, 75m, 1.5m, 400m, 380m, 95m, 380m, 0m, 100m, 0, 0, 0, 88m, "A"),
            ]))
            : Result.Failure<SupplierScorecardReportDto>(Error.Forbidden("Auth.Forbidden", "No scorecard permission.")),
        _ => throw new NotSupportedException(request.GetType().Name),
    });

    private sealed class RoutingSender(Func<object, Task<object>> route) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) => (TResponse)await route(request);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    public void Dispose() => _fixture.Dispose();
}
