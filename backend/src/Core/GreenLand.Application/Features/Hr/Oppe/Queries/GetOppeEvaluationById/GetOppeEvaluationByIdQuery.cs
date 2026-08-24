using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Oppe.DTOs;

namespace GreenLand.Application.Features.Hr.Oppe.Queries.GetOppeEvaluationById;

public sealed record GetOppeEvaluationByIdQuery(Guid Id) : IQuery<Result<OppeEvaluationDto>>, IRequirePermission
{
    public string PermissionCode => "hr:oppe:read";
}
