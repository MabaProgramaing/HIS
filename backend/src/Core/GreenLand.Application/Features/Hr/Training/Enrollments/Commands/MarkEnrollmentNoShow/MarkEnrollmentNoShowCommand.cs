using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentNoShow;

public sealed record MarkEnrollmentNoShowCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
