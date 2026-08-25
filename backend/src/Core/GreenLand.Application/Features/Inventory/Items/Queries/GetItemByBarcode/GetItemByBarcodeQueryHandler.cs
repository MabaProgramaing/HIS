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
            .ProjectToDto(dbContext)
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ItemDto>(Error.NotFound("Item.NotFoundByBarcode", $"No item found with barcode '{barcode}'."))
            : Result.Success(dto);
    }
}
