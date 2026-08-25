using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryCases;

public sealed record ListDisciplinaryCasesQuery(Guid? EmployeeId, DisciplinaryCaseStatus? Status, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<DisciplinaryCaseDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:disciplinary:read";
}
