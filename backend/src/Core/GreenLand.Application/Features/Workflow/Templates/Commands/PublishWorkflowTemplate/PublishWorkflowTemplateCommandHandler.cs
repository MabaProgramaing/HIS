using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.PublishWorkflowTemplate;

public sealed class PublishWorkflowTemplateCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishWorkflowTemplateCommand, Result<int>>
{
    public async Task<Result<int>> Handle(PublishWorkflowTemplateCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<int>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var versions = await dbContext.WorkflowNotificationTemplateVersions
            .Where(v => v.TemplateId == request.TemplateId)
            .ToListAsync(cancellationToken);
        if (versions.Count == 0)
            return Result.Failure<int>(Error.NotFound(
                "WorkflowTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        var draft = versions
            .Where(v => v.Status == WorkflowTemplateStatus.Draft)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();
        if (draft is null)
            return Result.Failure<int>(Error.Conflict(
                "WorkflowTemplate.NoDraft", "There is no draft version to publish."));

        var repository = unitOfWork.Repository<WorkflowNotificationTemplateVersion>();

        foreach (var published in versions.Where(v => v.Status == WorkflowTemplateStatus.Published))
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
