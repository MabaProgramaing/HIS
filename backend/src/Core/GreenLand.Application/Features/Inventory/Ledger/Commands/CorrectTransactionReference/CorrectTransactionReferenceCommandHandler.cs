using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;

/// <summary>
/// Reads and saves through IApplicationDbContext directly (like ReverseInventoryTransactionCommandHandler)
/// rather than the generic repository -- GetByIdAsync there returns an AsNoTracking instance, and
/// re-attaching it via Repository.Update() would collide with the transaction already being tracked in
/// this scope's DbContext when a Post and a Correct run back-to-back (e.g. through the pipeline).
/// Tracked EF change detection persists the mutation on SaveChangesAsync without a separate Update call.
/// </summary>
public sealed class CorrectTransactionReferenceCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CorrectTransactionReferenceCommand, Result>
{
    public async Task<Result> Handle(CorrectTransactionReferenceCommand request, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.InventoryTransactions
            .FirstOrDefaultAsync(t => t.Id == request.TransactionId, cancellationToken);

        if (transaction is null)
        {
            return Result.Failure(Error.NotFound(
                "InventoryTransaction.NotFound", $"Transaction '{request.TransactionId}' was not found."));
        }

        transaction.CorrectReference(request.NewReferenceNumber, request.NewReasonCode);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
