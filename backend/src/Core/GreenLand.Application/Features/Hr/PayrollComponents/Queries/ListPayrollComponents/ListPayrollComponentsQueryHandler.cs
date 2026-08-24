using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollComponents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Queries.ListPayrollComponents;

public sealed class ListPayrollComponentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollComponentsQuery, Result<IReadOnlyList<PayrollComponentDto>>>
{
    public async Task<Result<IReadOnlyList<PayrollComponentDto>>> Handle(ListPayrollComponentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollComponents.AsNoTracking();

        if (request.ComponentType is not null)
            query = query.Where(c => c.ComponentType == request.ComponentType);

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var components = await (
            from c in query
            join f in dbContext.Facilities.AsNoTracking() on c.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby c.CalculationOrder, c.Name
            select new PayrollComponentDto(
                c.Id, c.Code, c.Name, c.ArabicName, c.ComponentType.ToString(), c.CalculationMethod.ToString(),
                c.SourceEventType == null ? null : c.SourceEventType.ToString(), c.RateValue, c.CalculationOrder,
                c.RequiresManualAmountPerRun, c.FacilityId, f == null ? null : f.Name,
                c.EmployeeType == null ? null : c.EmployeeType.ToString(), c.MinJobGradeLevel, c.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PayrollComponentDto>>(components);
    }
}
