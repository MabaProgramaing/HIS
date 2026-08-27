using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.GetWorkflowDefinitionById;

public sealed record GetWorkflowDefinitionByIdQuery(Guid Id) : IQuery<Result<WorkflowDefinitionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
