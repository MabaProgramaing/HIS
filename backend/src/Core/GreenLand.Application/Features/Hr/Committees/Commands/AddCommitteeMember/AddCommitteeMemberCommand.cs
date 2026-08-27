using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Committees.Commands.AddCommitteeMember;

public sealed record AddCommitteeMemberCommand(Guid CommitteeId, Guid EmployeeId, CommitteeMemberRole Role) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:write";
}
