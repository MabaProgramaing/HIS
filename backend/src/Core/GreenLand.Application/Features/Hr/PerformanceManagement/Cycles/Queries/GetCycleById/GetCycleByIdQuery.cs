using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.GetCycleById;

public sealed record GetCycleByIdQuery(Guid Id) : IQuery<Result<PerformanceReviewCycleDto>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:read";
}
