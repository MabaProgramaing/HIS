using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;

/// <summary>Admin-triggered for this phase -- a real scheduled job wiring this up automatically is out of
/// scope (spec §102 Escalation Engine); this makes the capability itself real and exercisable.</summary>
public sealed record EvaluateSlaBreachesCommand : ICommand<Result<List<Guid>>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
