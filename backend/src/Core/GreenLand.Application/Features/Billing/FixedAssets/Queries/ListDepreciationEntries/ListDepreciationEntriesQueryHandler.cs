using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListDepreciationEntries;

public sealed class ListDepreciationEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDepreciationEntriesQuery, Result<IReadOnlyList<DepreciationEntryDto>>>
{
    public async Task<Result<IReadOnlyList<DepreciationEntryDto>>> Handle(ListDepreciationEntriesQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .OrderByDescending(e => e.PeriodEndDate)
            .Select(e => new DepreciationEntryDto(e.Id, e.FixedAssetId, e.PeriodEndDate, e.Amount, e.JournalEntryId, e.Units))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<DepreciationEntryDto>>(entries);
    }
}
