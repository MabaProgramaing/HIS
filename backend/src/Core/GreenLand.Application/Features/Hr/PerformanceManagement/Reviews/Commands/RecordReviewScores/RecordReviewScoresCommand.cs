using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.RecordReviewScores;

public sealed record RecordReviewScoresCommand(
    Guid Id,
    decimal GoalsScore,
    decimal CompetenciesScore,
    decimal BehaviorScore,
    decimal AttendanceScore,
    string? ManagerComments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
