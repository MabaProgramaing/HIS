using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.AddDevelopmentActivity;

public sealed record AddDevelopmentActivityCommand(
    Guid PlanId,
    string Description,
    DateOnly TargetDate,
    Guid? TrainingCourseId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
