using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.GetOnboardingTemplateById;

public sealed class GetOnboardingTemplateByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOnboardingTemplateByIdQuery, Result<OnboardingTemplateDto>>
{
    public async Task<Result<OnboardingTemplateDto>> Handle(GetOnboardingTemplateByIdQuery request, CancellationToken cancellationToken)
    {
        var template = await dbContext.OnboardingTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (template is null)
            return Result.Failure<OnboardingTemplateDto>(Error.NotFound("OnboardingTemplate.NotFound", $"Onboarding template '{request.Id}' was not found."));

        var jobName = template.JobId is null
            ? null
            : await dbContext.Jobs.AsNoTracking().Where(j => j.Id == template.JobId).Select(j => j.Name).FirstOrDefaultAsync(cancellationToken);

        var orgUnitName = template.OrgUnitId is null
            ? null
            : await dbContext.OrgUnits.AsNoTracking().Where(u => u.Id == template.OrgUnitId).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken);

        var facilityName = template.FacilityId is null
            ? null
            : await dbContext.Facilities.AsNoTracking().Where(f => f.Id == template.FacilityId).Select(f => f.Name).FirstOrDefaultAsync(cancellationToken);

        var tasks = await dbContext.OnboardingTemplateTasks.AsNoTracking()
            .Where(t => t.TemplateId == template.Id)
            .OrderBy(t => t.Sequence)
            .Select(t => new OnboardingTemplateTaskDto(
                t.Id, t.TaskName, t.Description, t.OwnerRole, t.DueDaysFromStart, t.IsMandatory, t.RequiredEvidence, t.Sequence))
            .ToListAsync(cancellationToken);

        var dto = new OnboardingTemplateDto(
            template.Id, template.Name, template.Description, template.JobId, jobName,
            template.EmployeeType == null ? null : template.EmployeeType.ToString(), template.OrgUnitId, orgUnitName,
            template.FacilityId, facilityName, template.IsActive, template.CreatedAt, tasks);

        return Result.Success(dto);
    }
}
