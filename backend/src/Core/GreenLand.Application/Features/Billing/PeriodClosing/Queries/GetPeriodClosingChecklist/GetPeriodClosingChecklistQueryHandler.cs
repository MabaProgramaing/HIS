using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PeriodClosing.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Queries.GetPeriodClosingChecklist;

public sealed class GetPeriodClosingChecklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPeriodClosingChecklistQuery, Result<PeriodClosingChecklistDto>>
{
    public async Task<Result<PeriodClosingChecklistDto>> Handle(GetPeriodClosingChecklistQuery request, CancellationToken cancellationToken)
    {
        var checklist = await dbContext.PeriodClosingChecklists.AsNoTracking()
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.FiscalPeriodId == request.FiscalPeriodId, cancellationToken);

        if (checklist is null)
            return Result.Failure<PeriodClosingChecklistDto>(Error.NotFound("PeriodClosingChecklist.NotFound", "This fiscal period has no closing checklist yet."));

        var items = checklist.Items
            .OrderBy(i => i.SortOrder)
            .Select(i => new PeriodClosingChecklistItemDto(i.Id, i.TaskType, i.SortOrder, i.IsCompleted, i.CompletedAt, i.CompletedBy, i.Notes))
            .ToList();

        return Result.Success(new PeriodClosingChecklistDto(checklist.Id, checklist.FiscalPeriodId, checklist.IsFullyComplete, items));
    }
}
