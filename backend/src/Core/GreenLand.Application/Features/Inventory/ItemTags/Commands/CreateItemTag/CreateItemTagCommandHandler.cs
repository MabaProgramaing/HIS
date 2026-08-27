using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;

public sealed class CreateItemTagCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateItemTagCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateItemTagCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        var exists = await dbContext.ItemTags.AsNoTracking().AnyAsync(t => t.Name == name, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("ItemTag.NameTaken", $"Tag name '{name}' is already in use."));

        var tag = ItemTag.Create(request.Name, request.ArabicName);

        await unitOfWork.Repository<ItemTag>().AddAsync(tag, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(tag.Id);
    }
}
