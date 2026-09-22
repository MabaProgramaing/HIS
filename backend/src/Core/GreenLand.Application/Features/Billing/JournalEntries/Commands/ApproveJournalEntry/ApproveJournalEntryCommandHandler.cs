using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;

public sealed class ApproveJournalEntryCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<ApproveJournalEntryCommand, Result>
{
    public async Task<Result> Handle(ApproveJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var journalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (journalEntry is null)
            return Result.Failure(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        // Segregation of duties (spec §58 Maker-Checker): whoever drafted the entry cannot also be
        // the one who approves it, the same rule PurchaseInvoice.OverrideMatch already enforces for
        // its own maker-checker pair. A null CreatedBy (a system-posted entry, which never actually
        // reaches this handler in practice -- see RunDepreciation/RunCurrencyRevaluation/PostingRule,
        // which call JournalEntry.Approve() directly in the same request as the draft) has no human
        // creator to compare against, so it is never blocked by this check.
        if (journalEntry.CreatedBy is not null && string.Equals(journalEntry.CreatedBy, currentUser.Username, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(Error.Forbidden(
                "JournalEntry.ApprovedBySameUser", "The person who drafted this journal entry cannot also approve it."));
        }

        try
        {
            journalEntry.Approve();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("JournalEntry.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<JournalEntry>().Update(journalEntry);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
