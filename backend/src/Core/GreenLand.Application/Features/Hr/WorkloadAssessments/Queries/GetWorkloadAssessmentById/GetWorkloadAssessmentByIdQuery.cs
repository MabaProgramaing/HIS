using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetWorkloadAssessmentById;

public sealed record GetWorkloadAssessmentByIdQuery(Guid Id) : IQuery<Result<WorkloadAssessmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:read";
}
