using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Queries.GetItemByBarcode;

public sealed class GetItemByBarcodeQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetItemByBarcodeQuery, Result<ItemDto>>
{
    public async Task<Result<ItemDto>> Handle(GetItemByBarcodeQuery request, CancellationToken cancellationToken)
    {
        var barcode = request.Barcode.Trim();

        var dto = await dbContext.Items
            .AsNoTracking()
            .Where(i => i.Barcode == barcode)
            .Join(dbContext.ItemCategories.AsNoTracking(), i => i.CategoryId, c => c.Id, (i, c) => new { i, c })
            .Join(dbContext.UnitsOfMeasure.AsNoTracking(), x => x.i.BaseUomId, u => u.Id, (x, u) => new ItemDto(
                x.i.Id,
                x.i.Code,
                x.i.Name,
                x.i.ArabicName,
                x.i.Description,
                x.i.Barcode,
                x.i.CategoryId,
                x.c.Name,
                x.i.BaseUomId,
                u.Code,
                x.i.LotTrackingRequired,
                x.i.ExpiryTrackingRequired,
                x.i.MinQuantity,
                x.i.IsActive,
                x.i.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ItemDto>(Error.NotFound("Item.NotFoundByBarcode", $"No item found with barcode '{barcode}'."))
            : Result.Success(dto);
    }
}
