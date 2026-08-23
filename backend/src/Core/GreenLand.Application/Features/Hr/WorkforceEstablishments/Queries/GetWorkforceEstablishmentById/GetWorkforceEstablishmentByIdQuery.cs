using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceEstablishments.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Queries.GetWorkforceEstablishmentById;

public sealed record GetWorkforceEstablishmentByIdQuery(Guid Id) : IQuery<Result<WorkforceEstablishmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-establishments:read";
}
