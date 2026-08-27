using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolMember;

public sealed record RemoveStaffingPoolMemberCommand(Guid MemberId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
