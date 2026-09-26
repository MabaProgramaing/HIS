using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Roles.Queries.ListRoles;

public sealed class ListRolesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRolesQuery, Result<PagedResult<RoleDto>>>
{
    public async Task<Result<PagedResult<RoleDto>>> Handle(ListRolesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Roles.AsNoTracking().OrderBy(r => r.Name).ThenBy(r => r.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new RoleDto(r.Id, r.Name, r.Description, r.Permissions.Select(p => p.Code).ToList()))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<RoleDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
