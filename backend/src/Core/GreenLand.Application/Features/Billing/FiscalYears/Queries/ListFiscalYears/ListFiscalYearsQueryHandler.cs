using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FiscalYears.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FiscalYears.Queries.ListFiscalYears;

public sealed class ListFiscalYearsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFiscalYearsQuery, Result<IReadOnlyList<FiscalYearDto>>>
{
    public async Task<Result<IReadOnlyList<FiscalYearDto>>> Handle(ListFiscalYearsQuery request, CancellationToken cancellationToken)
    {
        var fiscalYears = await dbContext.FiscalYears
            .AsNoTracking()
            .OrderByDescending(y => y.StartDate)
            .Select(y => new FiscalYearDto(y.Id, y.Code, y.Name, y.StartDate, y.EndDate, y.Status))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<FiscalYearDto>>(fiscalYears);
    }
}
