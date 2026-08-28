using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FiscalPeriods.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Queries.ListFiscalPeriods;

public sealed class ListFiscalPeriodsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFiscalPeriodsQuery, Result<IReadOnlyList<FiscalPeriodDto>>>
{
    public async Task<Result<IReadOnlyList<FiscalPeriodDto>>> Handle(ListFiscalPeriodsQuery request, CancellationToken cancellationToken)
    {
        var fiscalPeriods = await dbContext.FiscalPeriods
            .AsNoTracking()
            .Where(p => p.FiscalYearId == request.FiscalYearId)
            .OrderBy(p => p.StartDate)
            .Select(p => new FiscalPeriodDto(p.Id, p.FiscalYearId, p.Name, p.StartDate, p.EndDate, p.Status))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<FiscalPeriodDto>>(fiscalPeriods);
    }
}
