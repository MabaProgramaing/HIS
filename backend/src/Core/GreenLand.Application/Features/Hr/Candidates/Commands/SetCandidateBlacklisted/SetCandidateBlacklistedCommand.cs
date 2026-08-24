using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.SetCandidateBlacklisted;

public sealed record SetCandidateBlacklistedCommand(Guid Id, bool Blacklisted, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
