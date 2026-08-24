using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.CreateOvertimeRequest;

public sealed record CreateOvertimeRequestCommand(
    Guid EmployeeId, Guid RequestedByEmployeeId, OvertimeType Type, DateOnly OvertimeDate, decimal RequestedHours, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:overtime:write";
}
