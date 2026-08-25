using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.AcknowledgeReview;

public sealed record AcknowledgeReviewCommand(Guid Id, string? EmployeeComments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
