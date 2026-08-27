using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.UpdateWorkflowTemplateDraft;

public sealed class UpdateWorkflowTemplateDraftCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<UpdateWorkflowTemplateDraftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(UpdateWorkflowTemplateDraftCommand request, CancellationToken cancellationToken)
    {
        var templateExists = await dbContext.WorkflowNotificationTemplates.AsNoTracking()
            .AnyAsync(t => t.Id == request.TemplateId, cancellationToken);
        if (!templateExists)
            return Result.Failure<Guid>(Error.NotFound(
                "WorkflowTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        var versions = await dbContext.WorkflowNotificationTemplateVersions
            .Where(v => v.TemplateId == request.TemplateId)
            .ToListAsync(cancellationToken);
        var latest = versions.OrderByDescending(v => v.VersionNumber).First();

        if (latest.Status == WorkflowTemplateStatus.Draft)
        {
            latest.UpdateContent(request.Subject, request.Body, request.AllowedVariablesCsv);
            unitOfWork.Repository<WorkflowNotificationTemplateVersion>().Update(latest);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(latest.Id);
        }

        var draft = WorkflowNotificationTemplateVersion.Create(
            request.TemplateId, latest.VersionNumber + 1, request.Subject, request.Body, request.AllowedVariablesCsv);
        await unitOfWork.Repository<WorkflowNotificationTemplateVersion>().AddAsync(draft, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(draft.Id);
    }
}
