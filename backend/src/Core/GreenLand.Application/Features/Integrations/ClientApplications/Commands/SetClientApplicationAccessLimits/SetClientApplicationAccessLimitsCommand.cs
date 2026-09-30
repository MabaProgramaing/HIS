using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationAccessLimits;

/// <summary>
/// Sets where an application may call from (an empty list means anywhere) and how many requests a minute its keys may make in
/// total (null means the server default). Both narrow what a stolen or runaway key can do.
/// </summary>
public sealed record SetClientApplicationAccessLimitsCommand(Guid Id, IReadOnlyList<string> AllowedIpRanges, int? RateLimitPerMinute)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:write";
}
