using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.PublishWorkflowDefinition;

public sealed class PublishWorkflowDefinitionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishWorkflowDefinitionCommand, Result<int>>
{
    public async Task<Result<int>> Handle(PublishWorkflowDefinitionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<int>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var versions = await dbContext.WorkflowDefinitionVersions
            .Where(v => v.WorkflowDefinitionId == request.DefinitionId)
            .ToListAsync(cancellationToken);

        if (versions.Count == 0)
            return Result.Failure<int>(Error.NotFound(
                "WorkflowDefinition.NotFound", $"Workflow definition '{request.DefinitionId}' was not found."));

        var draft = versions
            .Where(v => v.Status is WorkflowDefinitionVersionStatus.Draft or WorkflowDefinitionVersionStatus.Invalid)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        if (draft is null)
            return Result.Failure<int>(Error.Conflict(
                "WorkflowDefinition.NoDraft", "There is no draft version to publish."));

        var repository = unitOfWork.Repository<WorkflowDefinitionVersion>();

        // A failed Result rolls the transaction back, so a persisted Invalid status would not
        // survive anyway — the validation errors in the response are the feedback channel.
        if (!WorkflowGraphParser.TryParse(draft.StepsJson, out var graph, out var parseErrors))
            return Result.Failure<int>(Error.Validation(
                "WorkflowDefinition.InvalidGraph", string.Join(" ", parseErrors)));

        var validationErrors = WorkflowGraphValidator.Validate(graph!);
        if (validationErrors.Count > 0)
            return Result.Failure<int>(Error.Validation(
                "WorkflowDefinition.InvalidGraph", string.Join(" ", validationErrors)));

        foreach (var published in versions.Where(v => v.Status == WorkflowDefinitionVersionStatus.Published))
        {
            published.Deprecate();
            repository.Update(published);
        }

        draft.Publish(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        repository.Update(draft);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(draft.VersionNumber);
    }
}
