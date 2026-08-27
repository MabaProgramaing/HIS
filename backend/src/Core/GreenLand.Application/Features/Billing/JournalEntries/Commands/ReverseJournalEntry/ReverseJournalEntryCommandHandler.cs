using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ReverseJournalEntry;

/// <summary>The reversal itself is a system-generated correcting entry (spec §2 System-generated
/// Journals) mirroring a balanced, already-Posted original -- there's no new financial judgment for
/// a human to review, so unlike <see cref="CreateJournalEntry"/> this drives the reversal straight
/// through Submit/Approve/Post in one call rather than leaving it sitting in Draft.</summary>
public sealed class ReverseJournalEntryCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReverseJournalEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReverseJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var original = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "JournalEntry.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                original,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description);

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            original.MarkReversed(reversal.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("JournalEntry.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(original);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
