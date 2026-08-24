using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CreateOnboardingTemplate;

public sealed class CreateOnboardingTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOnboardingTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOnboardingTemplateCommand request, CancellationToken cancellationToken)
    {
        if (request.JobId is not null && !await dbContext.Jobs.AsNoTracking().AnyAsync(j => j.Id == request.JobId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("OnboardingTemplate.InvalidJob", "The specified job does not exist."));

        if (request.OrgUnitId is not null && !await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("OnboardingTemplate.InvalidOrgUnit", "The specified org unit does not exist."));

        if (request.FacilityId is not null && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("OnboardingTemplate.InvalidFacility", "The specified facility does not exist."));

        var template = OnboardingTemplate.Create(
            request.Name, request.Description, request.JobId, request.EmployeeType, request.OrgUnitId, request.FacilityId);

        var templateRepository = unitOfWork.Repository<OnboardingTemplate>();
        await templateRepository.AddAsync(template, cancellationToken);

        var taskRepository = unitOfWork.Repository<OnboardingTemplateTask>();

        foreach (var taskInput in request.Tasks)
        {
            var task = OnboardingTemplateTask.Create(
                template.Id, taskInput.TaskName, taskInput.Description, taskInput.OwnerRole,
                taskInput.DueDaysFromStart, taskInput.IsMandatory, taskInput.RequiredEvidence, taskInput.Sequence);

            await taskRepository.AddAsync(task, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}
