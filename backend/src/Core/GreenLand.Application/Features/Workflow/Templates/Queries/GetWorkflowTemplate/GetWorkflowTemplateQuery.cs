using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Templates.DTOs;

namespace GreenLand.Application.Features.Workflow.Templates.Queries.GetWorkflowTemplate;

public sealed record GetWorkflowTemplateQuery(Guid TemplateId)
    : IQuery<Result<WorkflowTemplateDetailDto>>, IRequirePermission
{
    public string PermissionCode => "workflow:templates:manage";
}
