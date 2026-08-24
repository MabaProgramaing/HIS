using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;

public sealed record CreateOnCallAssignmentCommand(
    Guid EmployeeId, Guid OrgUnitId, OnCallType Type, DateTimeOffset ScheduledStart, DateTimeOffset ScheduledEnd)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:write";
}
