using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.CancelCheque;

public sealed class CancelChequeCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelChequeCommand, Result<Guid?>>
{
    public async Task<Result<Guid?>> Handle(CancelChequeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Cheque>();
        var cheque = await repository.GetByIdAsync(request.ChequeId, cancellationToken);

        if (cheque is null)
            return Result.Failure<Guid?>(Error.NotFound("Cheque.NotFound", $"Cheque '{request.ChequeId}' was not found."));

        if (cheque.JournalEntryId is null)
        {
            try
            {
                cheque.Cancel(null);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid?>(Error.Validation("Cheque.InvalidTransition", ex.Message));
            }

            repository.Update(cheque);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success<Guid?>(null);
        }

        if (request.FiscalPeriodId is null || request.CancelDate is null)
            return Result.Failure<Guid?>(Error.Validation(
                "Cheque.MissingReversalDetails", "This cheque has already been posted -- a fiscal period and cancel date are required to reverse it."));

        var originalEntry = await dbContext.JournalEntries.Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == cheque.JournalEntryId, cancellationToken);

        if (originalEntry is null)
            return Result.Failure<Guid?>(Error.Validation("Cheque.MissingJournalEntry", "This cheque's journal entry could not be found."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid?>(Error.Validation(
                "Cheque.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                originalEntry,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId.Value,
                request.CancelDate.Value,
                request.Description ?? $"Cancelled cheque {cheque.ChequeNumber}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            originalEntry.MarkReversed(reversal.Id);
            cheque.Cancel(reversal.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid?>(Error.Validation("Cheque.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid?>(Error.Validation("Cheque.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(originalEntry);
        repository.Update(cheque);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success<Guid?>(reversal.Id);
    }
}
