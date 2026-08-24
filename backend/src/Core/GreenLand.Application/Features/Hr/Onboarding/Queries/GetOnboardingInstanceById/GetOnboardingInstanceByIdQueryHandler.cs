using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.GetOnboardingInstanceById;

public sealed class GetOnboardingInstanceByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOnboardingInstanceByIdQuery, Result<OnboardingInstanceDto>>
{
    public async Task<Result<OnboardingInstanceDto>> Handle(GetOnboardingInstanceByIdQuery request, CancellationToken cancellationToken)
    {
        var header = await (
            from i in dbContext.OnboardingInstances.AsNoTracking()
            where i.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on i.EmployeeId equals e.Id
            join t in dbContext.OnboardingTemplates.AsNoTracking() on i.TemplateId equals t.Id
            select new
            {
                i.Id,
                i.EmployeeId,
                EmployeeName = e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.EmployeeNumber,
                i.TemplateId,
                TemplateName = t.Name,
                i.StartedOn,
                i.Status,
                i.CompletedAt,
                i.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (header is null)
            return Result.Failure<OnboardingInstanceDto>(Error.NotFound("OnboardingInstance.NotFound", $"Onboarding instance '{request.Id}' was not found."));

        var tasks = await dbContext.OnboardingTaskInstances.AsNoTracking()
            .Where(t => t.InstanceId == header.Id)
            .OrderBy(t => t.Sequence)
            .Select(t => new OnboardingTaskInstanceDto(
                t.Id, t.TaskName, t.Description, t.OwnerRole, t.DueDate, t.IsMandatory, t.RequiredEvidence, t.Sequence,
                t.Status.ToString(), t.CompletedAt, t.CompletedBy, t.EvidenceNote))
            .ToListAsync(cancellationToken);

        var allMandatoryComplete = tasks.Where(t => t.IsMandatory).All(t => t.Status is nameof(OnboardingTaskStatus.Completed) or nameof(OnboardingTaskStatus.Skipped));

        var dto = new OnboardingInstanceDto(
            header.Id, header.EmployeeId, header.EmployeeName, header.EmployeeNumber, header.TemplateId, header.TemplateName,
            header.StartedOn, header.Status.ToString(), header.CompletedAt, allMandatoryComplete, header.CreatedAt, tasks);

        return Result.Success(dto);
    }
}
