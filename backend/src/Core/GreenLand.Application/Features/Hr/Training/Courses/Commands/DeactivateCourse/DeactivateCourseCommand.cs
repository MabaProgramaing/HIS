using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.DeactivateCourse;

public sealed record DeactivateCourseCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
