using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.ListPrepaidSchedules;

public sealed class ListPrepaidSchedulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPrepaidSchedulesQuery, Result<IReadOnlyList<PrepaidScheduleSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<PrepaidScheduleSummaryDto>>> Handle(ListPrepaidSchedulesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PrepaidSchedules.AsNoTracking().Include(s => s.Lines).AsQueryable();

        if (request.CompanyId is { } companyId)
            query = query.Where(s => s.CompanyId == companyId);

        var schedules = await query.OrderByDescending(s => s.Number).ToListAsync(cancellationToken);

        var dtos = schedules.Select(s => new PrepaidScheduleSummaryDto(
            s.Id, s.Number, s.Type.ToString(), s.Description, s.TotalAmount, s.Lines.Count, s.Lines.Count(l => l.Recognized), s.CompanyId))
            .ToList();

        return Result.Success<IReadOnlyList<PrepaidScheduleSummaryDto>>(dtos);
    }
}
