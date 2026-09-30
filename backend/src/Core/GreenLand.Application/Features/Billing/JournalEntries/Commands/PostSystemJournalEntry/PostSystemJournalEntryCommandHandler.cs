using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.PostSystemJournalEntry;

/// <summary>
/// Builds the entry through the same rules as a hand-keyed one, then drives it straight through
/// Submit/Approve/Post the way every other business-event posting does (invoices, payments, credit
/// notes): it is the accounting mechanics of an already-decided event, not a novel entry needing review.
/// Without the post it would sit as a Draft, and every report -- which counts Posted entries only --
/// would silently omit it.
/// </summary>
public sealed class PostSystemJournalEntryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostSystemJournalEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PostSystemJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var period = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (period is null || !period.CanAcceptPostings)
        {
            return Result.Failure<Guid>(Error.Validation(
                "JournalEntry.PeriodClosed",
                $"Fiscal period is {(period is null ? "missing" : period.Status.ToString())} and cannot accept new postings."));
        }

        var unused = await JournalEntryBuilder.EnsureSourceUnusedAsync(
            dbContext, request.SourceType, request.SourceId, cancellationToken);

        if (unused.IsFailure)
            return Result.Failure<Guid>(unused.FirstError);

        var built = await JournalEntryBuilder.BuildAsync(
            dbContext, dateTimeProvider, request.FiscalPeriodId, request.EntryDate, request.Description,
            request.Lines, request.SourceType, request.SourceId, cancellationToken);

        if (built.IsFailure)
            return Result.Failure<Guid>(built.FirstError);

        var journalEntry = built.Value;

        try
        {
            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
