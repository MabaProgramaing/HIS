using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSupplierScorecards;

/// <summary>
/// Ranking view across suppliers, sorted by OverallScore descending (suppliers with no computable
/// score -- no completed activity -- sort last, not treated as zero). See SupplierScorecardCalculator
/// for the shared per-supplier computation.
/// </summary>
public sealed class ListSupplierScorecardsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierScorecardsQuery, Result<IReadOnlyList<SupplierScorecardDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierScorecardDto>>> Handle(
        ListSupplierScorecardsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? supplierIds = null;

        if (!request.IncludeInactive)
        {
            supplierIds = await dbContext.Suppliers.AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => s.Id)
                .ToListAsync(cancellationToken);
        }

        var results = await SupplierScorecardCalculator.ComputeAsync(dbContext, supplierIds, cancellationToken, request.FacilityId);

        var ordered = results
            .OrderByDescending(r => r.OverallScore.HasValue)
            .ThenByDescending(r => r.OverallScore)
            .ThenBy(r => r.SupplierName)
            .ToList();

        return Result.Success<IReadOnlyList<SupplierScorecardDto>>(ordered);
    }
}
