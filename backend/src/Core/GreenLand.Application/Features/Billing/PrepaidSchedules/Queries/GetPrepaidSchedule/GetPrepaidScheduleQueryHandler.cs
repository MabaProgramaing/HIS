using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.GetPrepaidSchedule;

public sealed class GetPrepaidScheduleQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPrepaidScheduleQuery, Result<PrepaidScheduleDto>>
{
    public async Task<Result<PrepaidScheduleDto>> Handle(GetPrepaidScheduleQuery request, CancellationToken cancellationToken)
    {
        var schedule = await dbContext.PrepaidSchedules.AsNoTracking()
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (schedule is null)
            return Result.Failure<PrepaidScheduleDto>(Error.NotFound("PrepaidSchedule.NotFound", $"Prepaid schedule '{request.Id}' was not found."));

        var prepaidAccount = await dbContext.Accounts.AsNoTracking().FirstAsync(a => a.Id == schedule.PrepaidAccountId, cancellationToken);
        var recognitionAccount = await dbContext.Accounts.AsNoTracking().FirstAsync(a => a.Id == schedule.RecognitionAccountId, cancellationToken);

        var periodIds = schedule.Lines.Select(l => l.FiscalPeriodId).Distinct().ToList();
        var periodsById = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => periodIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var lines = schedule.Lines
            .OrderBy(l => periodsById[l.FiscalPeriodId])
            .Select(l => new PrepaidScheduleLineDto(l.Id, l.FiscalPeriodId, periodsById[l.FiscalPeriodId], l.Amount, l.Recognized, l.JournalEntryId))
            .ToList();

        var dto = new PrepaidScheduleDto(
            schedule.Id, schedule.Number, schedule.Type.ToString(),
            schedule.PrepaidAccountId, prepaidAccount.Code, prepaidAccount.Name,
            schedule.RecognitionAccountId, recognitionAccount.Code, recognitionAccount.Name,
            schedule.Description, schedule.TotalAmount, lines, schedule.CompanyId);

        return Result.Success(dto);
    }
}
