using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.EnrollEmployee;

public sealed record EnrollEmployeeCommand(Guid SessionId, Guid EmployeeId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
