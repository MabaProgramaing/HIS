using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;

/// <summary>
/// Reads and saves through IApplicationDbContext directly (like ReverseInventoryTransactionCommandHandler).
/// Written this way when the generic repository handed back a detached copy that Repository.Update()
/// then collided with, if a Post and a Correct ran back-to-back in one scope; the repository now
/// returns the tracked instance, so either style is safe, and tracked change detection persists the
/// mutation on SaveChangesAsync without a separate Update call.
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
