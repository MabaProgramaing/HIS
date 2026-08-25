using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.ListCycles;

public sealed record ListCyclesQuery(PerformanceReviewCycleStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<PerformanceReviewCycleDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:read";
}
