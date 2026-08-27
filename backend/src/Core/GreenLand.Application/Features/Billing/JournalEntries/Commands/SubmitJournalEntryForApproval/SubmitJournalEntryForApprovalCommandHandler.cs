using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.SubmitJournalEntryForApproval;

public sealed class SubmitJournalEntryForApprovalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitJournalEntryForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitJournalEntryForApprovalCommand request, CancellationToken cancellationToken)
    {
        var journalEntry = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (journalEntry is null)
            return Result.Failure(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        try
        {
            journalEntry.SubmitForApproval();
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
