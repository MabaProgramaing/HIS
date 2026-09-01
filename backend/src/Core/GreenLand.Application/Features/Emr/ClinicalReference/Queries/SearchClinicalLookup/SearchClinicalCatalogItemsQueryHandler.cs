using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;

public sealed class SearchClinicalCatalogItemsQueryHandler(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SearchClinicalCatalogItemsQuery, Result<IReadOnlyList<ClinicalLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalLookupItemDto>>> Handle(
        SearchClinicalCatalogItemsQuery request, CancellationToken cancellationToken)
    {
        var catalogCode = request.CatalogCode.Trim().ToLowerInvariant();
        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == catalogCode && c.IsActive)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (catalogId is null)
            return Result.Failure<IReadOnlyList<ClinicalLookupItemDto>>(Error.NotFound(
                "ClinicalCatalog.NotFound", $"No clinical catalog with code '{catalogCode}' exists."));

        var query = dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId && i.IsActive);

        if (!string.IsNullOrWhiteSpace(request.ParentCode))
        {
            var parentCode = request.ParentCode.Trim().ToUpperInvariant();
            var parentId = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => i.CatalogId == catalogId && i.Code == parentCode)
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync(cancellationToken);

            // An unknown parent narrows to nothing rather than falling back to the whole catalog:
            // silently widening the list is how a reason from another department gets recorded.
            query = query.Where(i => i.ParentId == parentId && parentId != null);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.NameEn.ToLower().Contains(term)
                || (i.NameAr != null && i.NameAr.ToLower().Contains(term))
                || i.Code.ToLower().Contains(term)
                || (i.SynonymsCsv != null && i.SynonymsCsv.ToLower().Contains(term))
                || (i.StandardCode != null && i.StandardCode.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(i => i.DisplayOrder).ThenBy(i => i.NameEn)
            .Take(request.Limit * 2)
            .ToListAsync(cancellationToken);

        // Effective-date window checked in memory (SQLite in tests cannot translate DateOnly ranges
        // reliably); the doubled Take above keeps the page full after filtering.
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);
        var dtos = items
            .Where(i => (i.EffectiveFrom is null || i.EffectiveFrom <= today)
                        && (i.EffectiveTo is null || today <= i.EffectiveTo))
            .Take(request.Limit)
            .Select(i => new ClinicalLookupItemDto(i.Id, i.Code, i.NameEn, i.NameAr, i.StandardCode))
            .ToList();

        return Result.Success<IReadOnlyList<ClinicalLookupItemDto>>(dtos);
    }
}
