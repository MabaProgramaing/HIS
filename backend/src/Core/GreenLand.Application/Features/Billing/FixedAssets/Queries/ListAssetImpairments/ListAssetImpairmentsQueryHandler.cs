using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListAssetImpairments;

public sealed class ListAssetImpairmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAssetImpairmentsQuery, Result<IReadOnlyList<AssetImpairmentDto>>>
{
    public async Task<Result<IReadOnlyList<AssetImpairmentDto>>> Handle(ListAssetImpairmentsQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => e.FixedAssetId == request.FixedAssetId)
            .OrderByDescending(e => e.ImpairmentDate)
            .Select(e => new AssetImpairmentDto(e.Id, e.FixedAssetId, e.ImpairmentDate, e.Amount, e.JournalEntryId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AssetImpairmentDto>>(entries);
    }
}
