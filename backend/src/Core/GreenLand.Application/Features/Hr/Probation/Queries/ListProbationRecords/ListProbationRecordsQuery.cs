using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Probation.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Probation.Queries.ListProbationRecords;

public sealed record ListProbationRecordsQuery(
    Guid? EmployeeId = null,
    ProbationStatus? Status = null,
    bool OpenOnly = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<ProbationRecordSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:probation:read";
}
