using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.ListReviews;

public sealed record ListReviewsQuery(
    Guid? EmployeeId, Guid? CycleId, PerformanceReviewStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<PerformanceReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:read";
}
