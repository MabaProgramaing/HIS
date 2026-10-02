using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetModuleUserCounts;

/// <summary>
/// How many active accounts can open each module -- the "2,341 users" line on the launcher's module
/// cards. Gated on the launcher itself (<c>module:shell</c>): anyone who can see the cards may see
/// the counts, and a count reveals no one.
/// </summary>
public sealed record GetModuleUserCountsQuery : IQuery<Result<IReadOnlyList<ModuleUserCountDto>>>, IRequirePermission
{
    public string PermissionCode => "module:shell";
}

public sealed record ModuleUserCountDto(string ModuleCode, int ActiveUsers);
