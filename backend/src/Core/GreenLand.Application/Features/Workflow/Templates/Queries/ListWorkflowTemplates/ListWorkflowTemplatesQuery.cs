using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Templates.DTOs;

namespace GreenLand.Application.Features.Workflow.Templates.Queries.ListWorkflowTemplates;

public sealed record ListWorkflowTemplatesQuery()
    : IQuery<Result<IReadOnlyList<WorkflowTemplateSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:templates:manage";
}
