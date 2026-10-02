using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Queries.ListCustomerGroups;

public sealed class ListCustomerGroupsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomerGroupsQuery, Result<IReadOnlyList<CustomerGroupDto>>>
{
    public async Task<Result<IReadOnlyList<CustomerGroupDto>>> Handle(ListCustomerGroupsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CustomerGroups.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(g => g.IsActive);

        var groups = await query
            .OrderBy(g => g.Code)
            .Select(g => new CustomerGroupDto(
                g.Id, g.Code, g.NameEn, g.NameAr, g.IsActive, dbContext.Customers.Count(c => c.CustomerGroupId == g.Id)))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CustomerGroupDto>>(groups);
    }
}
