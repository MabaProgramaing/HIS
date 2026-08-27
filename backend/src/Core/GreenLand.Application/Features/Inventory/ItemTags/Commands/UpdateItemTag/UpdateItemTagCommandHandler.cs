using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.UpdateItemTag;

public sealed class UpdateItemTagCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateItemTagCommand, Result>
{
    public async Task<Result> Handle(UpdateItemTagCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ItemTag>();

        var tag = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (tag is null)
            return Result.Failure(Error.NotFound("ItemTag.NotFound", $"Item tag '{request.Id}' was not found."));

        var name = request.Name.Trim();

        var nameTaken = await dbContext.ItemTags.AsNoTracking()
            .AnyAsync(t => t.Name == name && t.Id != request.Id, cancellationToken);

        if (nameTaken)
            return Result.Failure(Error.Conflict("ItemTag.NameTaken", $"Tag name '{name}' is already in use."));

        tag.Update(request.Name, request.ArabicName);

        repository.Update(tag);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
