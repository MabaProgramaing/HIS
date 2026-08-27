using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.PublishWorkflowTemplate;

public sealed record PublishWorkflowTemplateCommand(Guid TemplateId)
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "workflow:templates:manage";
}
