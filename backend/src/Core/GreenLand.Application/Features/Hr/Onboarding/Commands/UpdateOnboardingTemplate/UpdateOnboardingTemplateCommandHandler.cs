using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.UpdateOnboardingTemplate;

public sealed class UpdateOnboardingTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateOnboardingTemplateCommand, Result>
{
    public async Task<Result> Handle(UpdateOnboardingTemplateCommand request, CancellationToken cancellationToken)
    {
        var templateRepository = unitOfWork.Repository<OnboardingTemplate>();

        var template = await templateRepository.GetByIdAsync(request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("OnboardingTemplate.NotFound", $"Onboarding template '{request.Id}' was not found."));

        if (request.JobId is not null && !await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken))
            return Result.Failure(Error.Validation("OnboardingTemplate.InvalidJob", "The specified job does not exist."));

        if (request.OrgUnitId is not null && !await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken))
            return Result.Failure(Error.Validation("OnboardingTemplate.InvalidOrgUnit", "The specified org unit does not exist."));

        if (request.FacilityId is not null && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken))
            return Result.Failure(Error.Validation("OnboardingTemplate.InvalidFacility", "The specified facility does not exist."));

        template.Update(request.Name, request.Description, request.JobId, request.EmployeeType, request.OrgUnitId, request.FacilityId);
        templateRepository.Update(template);

        var taskRepository = unitOfWork.Repository<OnboardingTemplateTask>();

        var existingTasks = await taskRepository.ListAsync(new OnboardingTemplateTasksByTemplateIdSpec(template.Id), cancellationToken);

        foreach (var existingTask in existingTasks)
            await taskRepository.SoftDeleteAsync(existingTask.Id, cancellationToken);

        foreach (var taskInput in request.Tasks)
        {
            var task = OnboardingTemplateTask.Create(
                template.Id, taskInput.TaskName, taskInput.Description, taskInput.OwnerRole,
                taskInput.DueDaysFromStart, taskInput.IsMandatory, taskInput.RequiredEvidence, taskInput.Sequence);

            await taskRepository.AddAsync(task, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
