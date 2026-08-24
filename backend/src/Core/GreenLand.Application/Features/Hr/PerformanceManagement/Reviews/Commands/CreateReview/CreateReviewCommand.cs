using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CreateReview;

public sealed record CreateReviewCommand(
    Guid EmployeeId,
    Guid CycleId,
    Guid ReviewerId,
    PerformanceReviewType ReviewType,
    DateOnly PeriodStart,
    DateOnly PeriodEnd) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
