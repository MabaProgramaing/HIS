using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.GetGrievanceById;

public sealed record GetGrievanceByIdQuery(Guid Id) : IQuery<Result<GrievanceDto>>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:read";
}
