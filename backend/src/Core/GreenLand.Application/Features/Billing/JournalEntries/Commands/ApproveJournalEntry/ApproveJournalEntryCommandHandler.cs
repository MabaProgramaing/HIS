using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;

public sealed class ApproveJournalEntryCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<ApproveJournalEntryCommand, Result>
{
    public async Task<Result> Handle(ApproveJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var journalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (journalEntry is null)
            return Result.Failure(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        // Maker-checker, enforced rather than described (HIS-157). Ported from
        // ApprovePayrollRunCommandHandler, including the "is not null" half: an entry drafted before
        // this field existed has no recorded drafter, and a missing drafter is not evidence that THIS
        // approver was the one.
        if (journalEntry.CreatedByUserId is not null && currentUser.UserId == journalEntry.CreatedByUserId)
        {
            return Result.Failure(Error.Forbidden(
                "JournalEntry.CannotApproveOwnEntry",
                "You cannot approve a journal entry you drafted."));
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
