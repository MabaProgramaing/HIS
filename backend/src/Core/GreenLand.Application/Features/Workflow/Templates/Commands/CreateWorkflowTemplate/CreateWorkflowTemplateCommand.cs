using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.CreateWorkflowTemplate;

public sealed record CreateWorkflowTemplateCommand(
    string Code,
    WorkflowNotificationChannel Channel,
    string Locale,
    string? Description,
    string Subject,
    string Body,
    string AllowedVariablesCsv)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:templates:manage";
}
