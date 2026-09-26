using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

public sealed class ListClinicalCatalogsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalCatalogsQuery, Result<IReadOnlyList<ClinicalCatalogDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalCatalogDto>>> Handle(
        ListClinicalCatalogsQuery request, CancellationToken cancellationToken)
    {
        var catalogs = await dbContext.ClinicalCatalogs.AsNoTracking()
            .OrderBy(c => c.NameEn).ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var counts = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .GroupBy(i => i.CatalogId)
            .Select(g => new { CatalogId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.CatalogId, g => g.Count, cancellationToken);

        var dtos = catalogs
            .Select(c => new ClinicalCatalogDto(
                c.Id, c.Code, c.NameEn, c.NameAr, c.Description, c.IsSystem, c.IsActive,
                counts.GetValueOrDefault(c.Id)))
            .ToList();

        return Result.Success<IReadOnlyList<ClinicalCatalogDto>>(dtos);
    }
}

public sealed class ListClinicalCatalogItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalCatalogItemsQuery, Result<PagedResult<ClinicalCatalogItemDto>>>
{
    public async Task<Result<PagedResult<ClinicalCatalogItemDto>>> Handle(
        ListClinicalCatalogItemsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == request.CatalogId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.NameEn.ToLower().Contains(term)
                || (i.NameAr != null && i.NameAr.ToLower().Contains(term))
                || i.Code.ToLower().Contains(term)
                || (i.SynonymsCsv != null && i.SynonymsCsv.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(i => i.DisplayOrder).ThenBy(i => i.NameEn).ThenBy(i => i.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new ClinicalCatalogItemDto(
                i.Id, i.CatalogId, i.Code, i.NameEn, i.NameAr, i.DescriptionEn, i.DescriptionAr,
                i.ParentId, i.SynonymsCsv, i.StandardCode, i.CodingSystem, i.IsActive,
                i.DisplayOrder, i.EffectiveFrom, i.EffectiveTo))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ClinicalCatalogItemDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}
