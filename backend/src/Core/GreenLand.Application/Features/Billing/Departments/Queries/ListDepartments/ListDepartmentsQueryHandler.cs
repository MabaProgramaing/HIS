using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Departments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Departments.Queries.ListDepartments;

public sealed class ListDepartmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDepartmentsQuery, Result<IReadOnlyList<DepartmentDto>>>
{
    public async Task<Result<IReadOnlyList<DepartmentDto>>> Handle(ListDepartmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Departments.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new DepartmentDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<DepartmentDto>>(items);
    }
}
