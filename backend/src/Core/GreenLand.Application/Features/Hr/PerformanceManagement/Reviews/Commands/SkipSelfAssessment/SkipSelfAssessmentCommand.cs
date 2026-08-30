using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SkipSelfAssessment;

public sealed record SkipSelfAssessmentCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
