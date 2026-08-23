using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.DTOs;

namespace GreenLand.Application.Features.Shared.AppUsers.Queries.GetAppUserById;

public sealed record GetAppUserByIdQuery(Guid Id) : IQuery<Result<AppUserDto>>, IRequirePermission
{
    public string PermissionCode => "admin:users:read";
}
