using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Commands.AssignEmployeeShift;

public sealed record AssignEmployeeShiftCommand(Guid EmployeeId, Guid ShiftId, DateOnly EffectiveFrom) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:shifts:write";
}
