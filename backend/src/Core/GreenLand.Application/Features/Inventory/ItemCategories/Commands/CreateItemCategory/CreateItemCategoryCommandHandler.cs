using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;

public sealed class CreateItemCategoryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateItemCategoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateItemCategoryCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var exists = await dbContext.ItemCategories.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("ItemCategory.CodeTaken", $"Category code '{code}' is already in use."));

        var category = ItemCategory.Create(request.Code, request.Name, request.ArabicName);

        await unitOfWork.Repository<ItemCategory>().AddAsync(category, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(category.Id);
    }
}
