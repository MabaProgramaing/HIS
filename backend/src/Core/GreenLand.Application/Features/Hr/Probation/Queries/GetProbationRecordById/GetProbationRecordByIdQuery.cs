using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Probation.DTOs;

namespace GreenLand.Application.Features.Hr.Probation.Queries.GetProbationRecordById;

public sealed record GetProbationRecordByIdQuery(Guid Id) : IQuery<Result<ProbationRecordDto>>, IRequirePermission
{
    public string PermissionCode => "hr:probation:read";
}
