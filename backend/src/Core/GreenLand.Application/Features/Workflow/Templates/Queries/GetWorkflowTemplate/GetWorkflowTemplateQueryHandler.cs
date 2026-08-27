using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Templates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Templates.Queries.GetWorkflowTemplate;

public sealed class GetWorkflowTemplateQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkflowTemplateQuery, Result<WorkflowTemplateDetailDto>>
{
    public async Task<Result<WorkflowTemplateDetailDto>> Handle(
        GetWorkflowTemplateQuery request, CancellationToken cancellationToken)
    {
        var template = await dbContext.WorkflowNotificationTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);
        if (template is null)
            return Result.Failure<WorkflowTemplateDetailDto>(Error.NotFound(
                "WorkflowTemplate.NotFound", $"Template '{request.TemplateId}' was not found."));

        var versions = await dbContext.WorkflowNotificationTemplateVersions.AsNoTracking()
            .Where(v => v.TemplateId == template.Id)
            .ToListAsync(cancellationToken);

        var versionDtos = versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new WorkflowTemplateVersionDto(
                v.Id, v.VersionNumber, v.Status.ToString(), v.Subject, v.Body,
                v.AllowedVariablesCsv, v.PublishedAt, v.CreatedAt))
            .ToList();

        return Result.Success(new WorkflowTemplateDetailDto(
            template.Id, template.Code, template.Channel.ToString(), template.Locale,
            template.Description, versionDtos));
    }
}
