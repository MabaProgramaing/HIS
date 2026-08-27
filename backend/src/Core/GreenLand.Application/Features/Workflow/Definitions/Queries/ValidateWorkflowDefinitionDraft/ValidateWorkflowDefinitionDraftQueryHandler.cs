using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.ValidateWorkflowDefinitionDraft;

public sealed class ValidateWorkflowDefinitionDraftQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ValidateWorkflowDefinitionDraftQuery, Result<IReadOnlyList<string>>>
{
    public async Task<Result<IReadOnlyList<string>>> Handle(
        ValidateWorkflowDefinitionDraftQuery request, CancellationToken cancellationToken)
    {
        var draft = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => v.WorkflowDefinitionId == request.DefinitionId
                        && (v.Status == WorkflowDefinitionVersionStatus.Draft
                            || v.Status == WorkflowDefinitionVersionStatus.Invalid))
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        if (draft is null)
            return Result.Failure<IReadOnlyList<string>>(Error.NotFound(
                "WorkflowDefinition.NoDraft", "There is no draft version to validate."));

        if (!WorkflowGraphParser.TryParse(draft.StepsJson, out var graph, out var parseErrors))
            return Result.Success<IReadOnlyList<string>>(parseErrors);

        return Result.Success<IReadOnlyList<string>>(WorkflowGraphValidator.Validate(graph!));
    }
}
