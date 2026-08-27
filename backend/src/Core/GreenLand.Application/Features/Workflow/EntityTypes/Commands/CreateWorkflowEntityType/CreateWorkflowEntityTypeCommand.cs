using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.EntityTypes.Commands.CreateWorkflowEntityType;

public sealed record CreateWorkflowEntityTypeCommand(string SourceModule, string Code, string DisplayName)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:manage";
}
