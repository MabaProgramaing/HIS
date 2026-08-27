using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Templates.DTOs;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Templates.Queries.ListWorkflowTemplates;

public sealed class ListWorkflowTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowTemplatesQuery, Result<IReadOnlyList<WorkflowTemplateSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowTemplateSummaryDto>>> Handle(
        ListWorkflowTemplatesQuery request, CancellationToken cancellationToken)
    {
        var templates = await dbContext.WorkflowNotificationTemplates.AsNoTracking()
            .OrderBy(t => t.Code).ThenBy(t => t.Channel).ThenBy(t => t.Locale)
            .ToListAsync(cancellationToken);

        var templateIds = templates.Select(t => t.Id).ToList();
        var versions = await dbContext.WorkflowNotificationTemplateVersions.AsNoTracking()
            .Where(v => templateIds.Contains(v.TemplateId))
            .Select(v => new { v.TemplateId, v.VersionNumber, v.Status })
            .ToListAsync(cancellationToken);

        var dtos = templates.Select(t =>
        {
            var own = versions.Where(v => v.TemplateId == t.Id).ToList();
            var latest = own.OrderByDescending(v => v.VersionNumber).First();
            var published = own.FirstOrDefault(v => v.Status == WorkflowTemplateStatus.Published);

            return new WorkflowTemplateSummaryDto(
                t.Id, t.Code, t.Channel.ToString(), t.Locale, t.Description,
                latest.VersionNumber, latest.Status.ToString(), published?.VersionNumber);
        }).ToList();

        return Result.Success<IReadOnlyList<WorkflowTemplateSummaryDto>>(dtos);
    }
}
