using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;

public sealed class PostJournalEntryCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUser)
    : IRequestHandler<PostJournalEntryCommand, Result>
{
    public async Task<Result> Handle(PostJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var journalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (journalEntry is null)
            return Result.Failure(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        // Guarded here as well as at Approve, because PayrollRun guards all three of its decision
        // points and for the same reason: posting is what makes an entry real in the ledger, and an
        // approval obtained by any other route must not leave the drafter free to post it themselves.
        // This does NOT require a third person -- the approver may post.
        if (journalEntry.CreatedByUserId is not null && currentUser.UserId == journalEntry.CreatedByUserId)
        {
            return Result.Failure(Error.Forbidden(
                "JournalEntry.CannotPostOwnEntry",
                "You cannot post a journal entry you drafted."));
        }

        // The period gate (spec §116-117) is enforced here, at Post time -- not at Draft/Submit/
        // Approve time -- because a period that was Open when the entry was drafted may have been
        // closed by someone else in the meantime.
        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == journalEntry.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "JournalEntry.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        try
        {
            journalEntry.Post(dateTimeProvider.UtcNow);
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
