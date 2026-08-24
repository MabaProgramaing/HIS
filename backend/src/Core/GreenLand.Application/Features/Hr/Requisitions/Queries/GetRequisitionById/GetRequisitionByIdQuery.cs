using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.GetRequisitionById;

public sealed record GetRequisitionByIdQuery(Guid Id) : IQuery<Result<RequisitionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:read";
}
