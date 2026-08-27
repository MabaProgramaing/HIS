using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Committees.Commands.CreateCommittee;

public sealed record CreateCommitteeCommand(string Name, string? Description) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:write";
}
