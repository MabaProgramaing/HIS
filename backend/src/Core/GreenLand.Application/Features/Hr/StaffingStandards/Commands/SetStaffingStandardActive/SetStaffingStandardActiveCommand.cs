using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.SetStaffingStandardActive;

public sealed record SetStaffingStandardActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:write";
}
