using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

public sealed class CreateJournalEntryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateJournalEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var built = await JournalEntryBuilder.BuildAsync(
            dbContext, dateTimeProvider, request.FiscalPeriodId, request.EntryDate, request.Description,
            request.Lines, sourceType: null, sourceId: null, cancellationToken);

        if (built.IsFailure)
            return Result.Failure<Guid>(built.FirstError);

        var journalEntry = built.Value;

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
