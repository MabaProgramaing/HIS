using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;

public sealed class ReverseAccrualCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReverseAccrualCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReverseAccrualCommand request, CancellationToken cancellationToken)
    {
        var accrual = await dbContext.Accruals.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (accrual is null)
            return Result.Failure<Guid>(Error.NotFound("Accrual.NotFound", $"Accrual '{request.Id}' was not found."));

        var original = await dbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == accrual.JournalEntryId, cancellationToken);

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "Accrual.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        JournalEntry reversal;

        try
        {
            reversal = JournalEntry.CreateReversal(
                original,
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FiscalPeriodId,
                request.EntryDate,
                request.Description ?? $"Reversal of accrual {accrual.Number}");

            reversal.SubmitForApproval();
            reversal.Approve();
            reversal.Post(dateTimeProvider.UtcNow);

            original.MarkReversed(reversal.Id);
            accrual.MarkReversed(reversal.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Accrual.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(reversal, cancellationToken);
        unitOfWork.Repository<JournalEntry>().Update(original);
        unitOfWork.Repository<Accrual>().Update(accrual);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
