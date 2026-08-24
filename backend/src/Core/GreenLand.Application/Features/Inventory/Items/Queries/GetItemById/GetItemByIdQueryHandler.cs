using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Queries.GetItemById;

public sealed class GetItemByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetItemByIdQuery, Result<ItemDto>>
{
    public async Task<Result<ItemDto>> Handle(GetItemByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Items
            .AsNoTracking()
            .Where(i => i.Id == request.Id)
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
            ? Result.Failure<ItemDto>(Error.NotFound("Item.NotFound", $"Item '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
