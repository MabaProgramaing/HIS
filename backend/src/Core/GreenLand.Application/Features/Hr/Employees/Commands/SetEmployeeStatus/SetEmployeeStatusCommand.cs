using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeStatus;

public sealed record SetEmployeeStatusCommand(Guid Id, EmploymentStatus Status) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
