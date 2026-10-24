using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Roles.Queries.GetRoleById;

public sealed class GetRoleByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRoleByIdQuery, Result<RoleDto>>
{
    public async Task<Result<RoleDto>> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Roles
            .AsNoTracking()
            .Where(r => r.Id == request.Id)
            .Select(r => new RoleDto(
                r.Id,
                r.Name,
                r.Description,
                r.Permissions.Select(p => p.Code).ToList(),
                r.IsDeleted,
                r.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<RoleDto>(Error.NotFound("Role.NotFound", $"Role '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
