using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// An export is the screen's own query walked to the end: every further page is the same record
/// re-positioned after the last row, so filters and scope cannot differ from what the user saw. And
/// it stops -- refused, not truncated -- past the row cap.
/// </summary>
public class ExportCollectBehaviorTests
{
    private sealed class ExportMode(bool on) : IExportModeAccessor
    {
        public bool IsExport => on;
    }

    /// <summary>Answers each re-sent page from a fixed row set, recording what it was asked for.</summary>
    private sealed class PagingSender(IReadOnlyList<PurchaseOrderSummaryDto> rows) : ISender
    {
        public List<(Guid? AfterId, int PageSize)> Asked { get; } = [];

        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            var query = (ListPurchaseOrdersQuery)(object)request;
            Asked.Add((query.AfterId, query.PageSize));

            var start = query.AfterId is { } after ? rows.ToList().FindIndex(r => r.Id == after) + 1 : 0;
            var page = rows.Skip(start).Take(query.PageSize).ToList();
            var next = start + page.Count < rows.Count ? page[^1].Id : (Guid?)null;

            return Task.FromResult((TResponse)(object)Result.Success(new CursorPagedResult<PurchaseOrderSummaryDto>(page, next)));
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            Task.CompletedTask;

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static PurchaseOrderSummaryDto Row(int n) =>
        new(Guid.CreateVersion7(), $"PO-{n:D4}", "Supplier", null, "Warehouse", null,
            Domain.Entities.Inventory.PurchaseOrderStatus.Draft, DateTimeOffset.UtcNow);

    private static Task<Result<CursorPagedResult<PurchaseOrderSummaryDto>>> FirstPage(IReadOnlyList<PurchaseOrderSummaryDto> rows) =>
        Task.FromResult(Result.Success(new CursorPagedResult<PurchaseOrderSummaryDto>(rows.Take(20).ToList(), rows[19].Id)));

    [Fact]
    public async Task WalksEveryPageOfTheSameQuery()
    {
        var rows = Enumerable.Range(1, 2_500).Select(Row).ToList();
        var sender = new PagingSender(rows);
        var query = new ListPurchaseOrdersQuery(null, null, null, "po", null, 20);
        var behavior = new ExportCollectBehavior<ListPurchaseOrdersQuery, Result<CursorPagedResult<PurchaseOrderSummaryDto>>>(new ExportMode(true), sender);

        var result = await behavior.Handle(query, _ => FirstPage(rows), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2_500, result.Value.Items.Count);
        Assert.Equal(2_500, result.Value.TotalCount);
        Assert.Null(result.Value.NextCursor);
        // Three pages of a thousand, each positioned after the previous page's last row.
        Assert.Equal(3, sender.Asked.Count);
        Assert.All(sender.Asked, a => Assert.Equal(ExportLimits.CollectPageSize, a.PageSize));
        Assert.Null(sender.Asked[0].AfterId);
        Assert.Equal(rows[999].Id, sender.Asked[1].AfterId);
    }

    [Fact]
    public async Task OutsideAnExport_IsAPassThrough()
    {
        var rows = Enumerable.Range(1, 50).Select(Row).ToList();
        var sender = new PagingSender(rows);
        var behavior = new ExportCollectBehavior<ListPurchaseOrdersQuery, Result<CursorPagedResult<PurchaseOrderSummaryDto>>>(new ExportMode(false), sender);

        var result = await behavior.Handle(new ListPurchaseOrdersQuery(null, null, null, null, null, 20), _ => FirstPage(rows), CancellationToken.None);

        Assert.Equal(20, result.Value.Items.Count);
        Assert.Empty(sender.Asked);
    }

    [Fact]
    public async Task PastTheCap_IsRefusedNotTruncated()
    {
        var rows = Enumerable.Range(1, ExportLimits.MaxRows + 1).Select(Row).ToList();
        var sender = new PagingSender(rows);
        var behavior = new ExportCollectBehavior<ListPurchaseOrdersQuery, Result<CursorPagedResult<PurchaseOrderSummaryDto>>>(new ExportMode(true), sender);

        var result = await behavior.Handle(new ListPurchaseOrdersQuery(null, null, null, null, null, 20), _ => FirstPage(rows), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ExportLimits.TooLargeCode, result.FirstError.Code);
    }

    [Fact]
    public void EveryCursorPagedInventoryList_CanBeWalked()
    {
        // A paged list that forgets the marker exports only its first page, silently. Every inventory
        // List*Query answering with a CursorPagedResult must implement IKeysetPagedQuery.
        var offenders = typeof(IKeysetPagedQuery).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory.", StringComparison.Ordinal) == true)
            .Where(t => t.Name.StartsWith("List", StringComparison.Ordinal) && t.Name.EndsWith("Query", StringComparison.Ordinal))
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)
                                                    && i.GetGenericArguments()[0] is { IsGenericType: true } r
                                                    && r.GetGenericArguments()[0] is { IsGenericType: true } p
                                                    && p.GetGenericTypeDefinition() == typeof(CursorPagedResult<>)))
            .Where(t => !typeof(IKeysetPagedQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(offenders.Count == 0, "Cursor-paged inventory lists an export cannot walk: " + string.Join(", ", offenders));
    }
}
