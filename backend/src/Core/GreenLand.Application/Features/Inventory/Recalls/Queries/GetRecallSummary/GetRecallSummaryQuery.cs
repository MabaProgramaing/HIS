using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Recalls.Queries.GetRecallSummary;

/// <summary>
/// The recall list's header figures, over every recall the filters match rather than the page on
/// screen: how many are live, how much stock they blocked between them, and how many batches that
/// took. Same filters as <see cref="ListProductRecallsQuery"/>, same estate-wide reach -- a recall is
/// a safety notice and the list is deliberately not facility-scoped (see FACILITY-SCOPING.md).
/// </summary>
public sealed record GetRecallSummaryQuery(
    string? Search = null,
    ProductRecallStatus? Status = null,
    RecallClassification? Classification = null,
    Guid? ItemId = null) : IQuery<Result<RecallSummaryDto>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:recalls:read";
}

/// <param name="TotalRecalls">Recalls matching the filters, whatever their status.</param>
/// <param name="OpenRecalls">Of those, the ones currently Active.</param>
/// <param name="QuantityBlocked">Stock blocked across every matching recall's lots.</param>
/// <param name="BatchesAffected">Lots blocked across every matching recall.</param>
public sealed record RecallSummaryDto(int TotalRecalls, int OpenRecalls, decimal QuantityBlocked, int BatchesAffected);

public sealed class GetRecallSummaryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRecallSummaryQuery, Result<RecallSummaryDto>>
{
    public async Task<Result<RecallSummaryDto>> Handle(GetRecallSummaryQuery request, CancellationToken cancellationToken)
    {
        var recalls = RecallFilters.Apply(dbContext.ProductRecalls.AsNoTracking(), request.Search, request.Status, request.Classification, request.ItemId);

        var totals = await recalls
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Open = g.Count(r => r.Status == ProductRecallStatus.Active),
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Lots are summed in their own query rather than through the recall navigation: a recall
        // with no lots still counts as a recall, and a grouped SUM over the join would not say so.
        var recallIds = recalls.Select(r => r.Id);
        var lots = await dbContext.ProductRecallLots.AsNoTracking()
            .Where(l => recallIds.Contains(l.ProductRecallId))
            .GroupBy(_ => 1)
            .Select(g => new { Quantity = g.Sum(l => l.QuantityBlocked), Batches = g.Count() })
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(new RecallSummaryDto(
            totals?.Total ?? 0, totals?.Open ?? 0, lots?.Quantity ?? 0m, lots?.Batches ?? 0));
    }
}
