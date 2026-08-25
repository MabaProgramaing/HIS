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
            .ProjectToDto(dbContext)
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ItemDto>(Error.NotFound("Item.NotFound", $"Item '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
