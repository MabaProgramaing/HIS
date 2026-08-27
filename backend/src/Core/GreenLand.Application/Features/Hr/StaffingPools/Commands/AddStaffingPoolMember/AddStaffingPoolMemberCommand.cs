using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolMember;

public sealed record AddStaffingPoolMemberCommand(Guid StaffingPoolId, Guid EmployeeId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
