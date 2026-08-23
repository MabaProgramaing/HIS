using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Roles.Queries.ListPermissions;

public sealed class ListPermissionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPermissionsQuery, Result<IReadOnlyCollection<PermissionDto>>>
{
    public async Task<Result<IReadOnlyCollection<PermissionDto>>> Handle(ListPermissionsQuery request, CancellationToken cancellationToken)
    {
        var permissions = await dbContext.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Code)
            .Select(p => new PermissionDto(p.Code, p.Description))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyCollection<PermissionDto>>(permissions);
    }
}
