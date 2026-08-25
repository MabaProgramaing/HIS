using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryActions;

public sealed record ListDisciplinaryActionsQuery(Guid CaseId) : IQuery<Result<List<DisciplinaryActionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:read";
}
