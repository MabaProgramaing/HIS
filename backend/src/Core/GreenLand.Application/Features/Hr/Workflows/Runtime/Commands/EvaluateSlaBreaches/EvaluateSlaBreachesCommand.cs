using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;

/// <summary>Admin-triggered on-demand run of the same evaluate-and-notify path the
/// <c>WorkflowEscalationNotificationJob</c> Hangfire recurring job (spec §103 Escalation Engine) already
/// runs automatically every 15 minutes -- kept so an administrator can force an immediate pass without
/// waiting for the next scheduled tick.</summary>
public sealed record EvaluateSlaBreachesCommand : ICommand<Result<List<Guid>>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
