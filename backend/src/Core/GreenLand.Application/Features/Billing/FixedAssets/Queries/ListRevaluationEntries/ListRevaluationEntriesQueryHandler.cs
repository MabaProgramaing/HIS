using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListRevaluationEntries;

public sealed class ListRevaluationEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRevaluationEntriesQuery, Result<IReadOnlyList<RevaluationEntryDto>>>
{
    public async Task<Result<IReadOnlyList<RevaluationEntryDto>>> Handle(ListRevaluationEntriesQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.RevaluationEntries.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .OrderByDescending(e => e.RevaluationDate)
            .Select(e => new RevaluationEntryDto(e.Id, e.FixedAssetId, e.RevaluationDate, e.Amount, e.JournalEntryId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RevaluationEntryDto>>(entries);
    }
}
