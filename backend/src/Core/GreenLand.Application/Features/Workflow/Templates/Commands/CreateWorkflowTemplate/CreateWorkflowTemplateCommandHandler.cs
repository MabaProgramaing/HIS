using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.CreateWorkflowTemplate;

public sealed class CreateWorkflowTemplateCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkflowTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkflowTemplateCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var locale = request.Locale.Trim().ToLowerInvariant();

        var exists = await dbContext.WorkflowNotificationTemplates.AsNoTracking()
            .AnyAsync(t => t.Code == code && t.Channel == request.Channel && t.Locale == locale, cancellationToken);
        if (exists)
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowTemplate.Exists", $"A template '{code}' already exists for that channel and locale."));

        var template = WorkflowNotificationTemplate.Create(code, request.Channel, locale, request.Description);
        await unitOfWork.Repository<WorkflowNotificationTemplate>().AddAsync(template, cancellationToken);

        var version = WorkflowNotificationTemplateVersion.Create(
            template.Id, 1, request.Subject, request.Body, request.AllowedVariablesCsv);
        await unitOfWork.Repository<WorkflowNotificationTemplateVersion>().AddAsync(version, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(template.Id);
    }
}
