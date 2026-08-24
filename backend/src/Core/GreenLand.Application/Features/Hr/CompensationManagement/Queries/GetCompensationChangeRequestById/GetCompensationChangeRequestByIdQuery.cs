using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.GetCompensationChangeRequestById;

public sealed record GetCompensationChangeRequestByIdQuery(Guid Id) : IQuery<Result<CompensationChangeRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:read";
}
