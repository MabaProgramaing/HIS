using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollAccountMappings;

public sealed class ListPayrollAccountMappingsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollAccountMappingsQuery, Result<List<PayrollAccountMappingDto>>>
{
    public async Task<Result<List<PayrollAccountMappingDto>>> Handle(ListPayrollAccountMappingsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollAccountMappings.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(m => m.IsActive);

        var mappings = await (
            from m in query
            join c in dbContext.PayrollComponents.AsNoTracking() on m.PayrollComponentId equals c.Id into components
            from c in components.DefaultIfEmpty()
            join cc in dbContext.CostCenters.AsNoTracking() on m.CostCenterId equals cc.Id into costCenters
            from cc in costCenters.DefaultIfEmpty()
            orderby m.AccountCode
            select new PayrollAccountMappingDto(
                m.Id, m.ComponentType == null ? null : m.ComponentType.ToString(), m.PayrollComponentId, c == null ? null : c.Name,
                m.CostCenterId, cc == null ? null : cc.Name, m.AccountCode, m.AccountName, m.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(mappings);
    }
}
