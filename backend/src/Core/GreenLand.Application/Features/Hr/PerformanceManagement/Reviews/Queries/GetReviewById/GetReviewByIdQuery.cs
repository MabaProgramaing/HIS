using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.GetReviewById;

public sealed record GetReviewByIdQuery(Guid Id) : IQuery<Result<PerformanceReviewDto>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:read";
}
