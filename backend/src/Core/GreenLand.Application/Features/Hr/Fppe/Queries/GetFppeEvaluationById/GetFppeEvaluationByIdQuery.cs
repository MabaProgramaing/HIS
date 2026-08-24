using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Fppe.DTOs;

namespace GreenLand.Application.Features.Hr.Fppe.Queries.GetFppeEvaluationById;

public sealed record GetFppeEvaluationByIdQuery(Guid Id) : IQuery<Result<FppeEvaluationDto>>, IRequirePermission
{
    public string PermissionCode => "hr:fppe:read";
}
