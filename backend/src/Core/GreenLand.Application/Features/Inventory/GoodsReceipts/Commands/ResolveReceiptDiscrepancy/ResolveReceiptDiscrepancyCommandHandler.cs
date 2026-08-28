using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.ResolveReceiptDiscrepancy;

/// <summary>
/// Closes one receiving discrepancy by naming how it was settled (spec §6.7). Resolution never
/// touches stock -- moving quantity back out of PendingInspection is quality inspection's job (P55);
/// this only records the commercial outcome against the supplier.
/// </summary>
public sealed class ResolveReceiptDiscrepancyCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<ResolveReceiptDiscrepancyCommand, Result>
{
    public async Task<Result> Handle(ResolveReceiptDiscrepancyCommand request, CancellationToken cancellationToken)
    {
        var goodsReceipt = await dbContext.GoodsReceipts
            .Include(g => g.Discrepancies)
            .FirstOrDefaultAsync(g => g.Id == request.GoodsReceiptId, cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure(Error.NotFound("GoodsReceipt.NotFound", $"Goods receipt '{request.GoodsReceiptId}' was not found."));

        var discrepancy = goodsReceipt.Discrepancies.FirstOrDefault(d => d.Id == request.DiscrepancyId);

        if (discrepancy is null)
        {
            return Result.Failure(Error.NotFound(
                "ReceiptDiscrepancy.NotFound", $"Discrepancy '{request.DiscrepancyId}' was not found on this goods receipt."));
        }

        try
        {
            discrepancy.Resolve(request.Resolution, request.ResolutionNote, currentUserService.UserId, dateTimeProvider.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("ReceiptDiscrepancy.InvalidResolution", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ReceiptDiscrepancy.AlreadyResolved", ex.Message));
        }

        unitOfWork.Repository<GoodsReceipt>().Update(goodsReceipt);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
