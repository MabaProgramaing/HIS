using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.GetDisciplinaryCaseById;

public sealed record GetDisciplinaryCaseByIdQuery(Guid Id) : IQuery<Result<DisciplinaryCaseDto>>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:read";
}
