using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.RecognizePrepaidScheduleLine;

public sealed class RecognizePrepaidScheduleLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecognizePrepaidScheduleLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecognizePrepaidScheduleLineCommand request, CancellationToken cancellationToken)
    {
        var schedule = await dbContext.PrepaidSchedules
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.PrepaidScheduleId, cancellationToken);

        if (schedule is null)
            return Result.Failure<Guid>(Error.NotFound("PrepaidSchedule.NotFound", $"Prepaid schedule '{request.PrepaidScheduleId}' was not found."));

        var line = schedule.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure<Guid>(Error.NotFound("PrepaidSchedule.LineNotFound", $"Schedule line '{request.LineId}' was not found on this schedule."));

        if (line.Recognized)
            return Result.Failure<Guid>(Error.Conflict("PrepaidSchedule.AlreadyRecognized", "This schedule line has already been recognized."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == line.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "PrepaidSchedule.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("PrepaidSchedule.NoBaseCurrency", "No base currency is configured yet."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            line.FiscalPeriodId,
            request.EntryDate,
            $"Recognition of {schedule.Number} for period ending {fiscalPeriod.EndDate}",
            sourceType: "PrepaidSchedule",
            sourceId: schedule.Id);

        try
        {
            if (schedule.Type == PrepaidScheduleType.PrepaidExpense)
            {
                journalEntry.AddLine(JournalEntryLine.Create(schedule.RecognitionAccountId, line.Amount, 0m, baseCurrency.Code, 1m, line.Amount, 0m, companyId: schedule.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(schedule.PrepaidAccountId, 0m, line.Amount, baseCurrency.Code, 1m, 0m, line.Amount, companyId: schedule.CompanyId));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(schedule.PrepaidAccountId, line.Amount, 0m, baseCurrency.Code, 1m, line.Amount, 0m, companyId: schedule.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(schedule.RecognitionAccountId, 0m, line.Amount, baseCurrency.Code, 1m, 0m, line.Amount, companyId: schedule.CompanyId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            schedule.RecognizeLine(request.LineId, journalEntry.Id);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PrepaidSchedule.InvalidTransition", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        unitOfWork.Repository<PrepaidSchedule>().Update(schedule);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
