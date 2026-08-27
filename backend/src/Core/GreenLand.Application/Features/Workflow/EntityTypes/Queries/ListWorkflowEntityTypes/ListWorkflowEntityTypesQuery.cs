using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.EntityTypes.Queries.ListWorkflowEntityTypes;

public sealed record ListWorkflowEntityTypesQuery()
    : IQuery<Result<IReadOnlyList<WorkflowEntityTypeDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:read";
}

public sealed record WorkflowEntityTypeDto(Guid Id, string SourceModule, string Code, string DisplayName);
