using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.CancelWorkflowInstance;

/// <summary>Administrative cancellation (spec §23): requires a reason, closes outstanding tasks and timers.</summary>
public sealed record CancelWorkflowInstanceCommand(Guid InstanceId, string Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:instances:cancel";
}
