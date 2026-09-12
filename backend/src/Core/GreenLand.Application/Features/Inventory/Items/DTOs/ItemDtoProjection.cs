using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.DTOs;

/// <summary>
/// The single item -> ItemDto projection (item joined to its category and base UoM), shared by the
/// list/by-id/by-barcode queries so the 15-field mapping lives in one place instead of three
/// copies that can drift. Stays an IQueryable composition so EF still translates it to one SQL
/// query -- callers apply their own Where/paging before or after.
/// </summary>
public static class ItemDtoProjection
{
    public static IQueryable<ItemDto> ProjectToDto(this IQueryable<Item> items, IApplicationDbContext dbContext) =>
        items
            .Join(dbContext.ItemCategories.AsNoTracking(), i => i.CategoryId, c => c.Id, (i, c) => new { i, c })
            .Join(dbContext.UnitsOfMeasure.AsNoTracking(), x => x.i.BaseUomId, u => u.Id, (x, u) => new ItemDto(
                x.i.Id,
                x.i.Code,
                x.i.Name,
                x.i.ArabicName,
                x.i.Description,
                x.i.Barcode,
                x.i.Gtin,
                x.i.UdiDeviceIdentifier,
                x.i.UdiIssuingAgency == null ? null : x.i.UdiIssuingAgency.Value.ToString(),
                x.i.CategoryId,
                x.c.Name,
                x.c.ArabicName,
                x.i.BaseUomId,
                u.Code,
                x.i.LotTrackingRequired,
                x.i.ExpiryTrackingRequired,
                x.i.SerialTrackingRequired,
                x.i.ManufacturerId,
                x.i.Type.ToString(),
                x.i.MinQuantity,
                x.i.UnitsPerCarton,
                x.i.IsActive,
                x.i.CreatedAt,
                x.i.Tags.Select(t => new ItemTagSummaryDto(t.Id, t.Name, t.ArabicName)).ToList()));
}
