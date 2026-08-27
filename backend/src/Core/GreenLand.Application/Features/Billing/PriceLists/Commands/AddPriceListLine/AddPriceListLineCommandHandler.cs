using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.AddPriceListLine;

public sealed class AddPriceListLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddPriceListLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPriceListLineCommand request, CancellationToken cancellationToken)
    {
        var priceList = await dbContext.PriceLists
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PriceListId, cancellationToken);

        if (priceList is null)
            return Result.Failure<Guid>(Error.NotFound("PriceListLine.NotFound", $"Price list '{request.PriceListId}' was not found."));

        var item = await dbContext.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken);

        if (item is null || !item.IsActive)
            return Result.Failure<Guid>(Error.Validation("PriceListLine.InvalidItem", $"Item must exist and be active (was {(item is null ? "not found" : item.Code)})."));

        PriceListLine line;

        try
        {
            line = priceList.AddLine(request.ItemId, request.Price, request.MinimumQuantity, request.EffectiveFrom, request.EffectiveTo);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PriceListLine.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PriceListLine.Invalid", ex.Message));
        }

        unitOfWork.Repository<PriceList>().Update(priceList);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified
        // rather than Added -- see RefundCustomerCreditCommandHandler's identical line.
        dbContext.PriceListLines.Add(line);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}
