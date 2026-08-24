using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetCareerDevelopmentGapAnalysis;

public sealed record GetCareerDevelopmentGapAnalysisQuery(Guid EmployeeId, Guid TargetPositionId)
    : IQuery<Result<CareerDevelopmentGapAnalysisDto>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:read";
}
