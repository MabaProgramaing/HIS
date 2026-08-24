using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.StartOnboarding;

public sealed class StartOnboardingCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<StartOnboardingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartOnboardingCommand request, CancellationToken cancellationToken)
    {
        var employee = await dbContext.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.Validation("Onboarding.InvalidEmployee", "The specified employee does not exist."));

        var position = await dbContext.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == employee.CurrentPositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Onboarding.InvalidPosition", "The employee's current position could not be resolved."));

        var alreadyInProgress = await dbContext.OnboardingInstances.AsNoTracking()
            .AnyAsync(i => i.EmployeeId == request.EmployeeId && i.Status == OnboardingInstanceStatus.InProgress, cancellationToken);

        if (alreadyInProgress)
            return Result.Failure<Guid>(Error.Conflict("Onboarding.AlreadyInProgress", "This employee already has an onboarding checklist in progress."));

        OnboardingTemplate? template;

        if (request.TemplateId is not null)
        {
            template = await dbContext.OnboardingTemplates.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.IsActive, cancellationToken);

            if (template is null)
                return Result.Failure<Guid>(Error.Validation("Onboarding.InvalidTemplate", "The specified onboarding template does not exist or is inactive."));
        }
        else
        {
            var candidates = await dbContext.OnboardingTemplates.AsNoTracking()
                .Where(t => t.IsActive
                    && (t.JobId == null || t.JobId == position.JobId)
                    && (t.EmployeeType == null || t.EmployeeType == employee.EmployeeType)
                    && (t.OrgUnitId == null || t.OrgUnitId == position.OrgUnitId)
                    && (t.FacilityId == null || t.FacilityId == position.FacilityId))
                .ToListAsync(cancellationToken);

            template = candidates
                .OrderByDescending(t =>
                    (t.JobId != null ? 1 : 0) + (t.EmployeeType != null ? 1 : 0) + (t.OrgUnitId != null ? 1 : 0) + (t.FacilityId != null ? 1 : 0))
                .FirstOrDefault();

            if (template is null)
                return Result.Failure<Guid>(Error.NotFound("Onboarding.NoMatchingTemplate", "No active onboarding template matches this employee's job, type, org unit, or facility."));
        }

        var templateTasks = await dbContext.OnboardingTemplateTasks.AsNoTracking()
            .Where(t => t.TemplateId == template.Id)
            .OrderBy(t => t.Sequence)
            .ToListAsync(cancellationToken);

        var startedOn = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var instance = OnboardingInstance.Create(request.EmployeeId, template.Id, startedOn);

        var instanceRepository = unitOfWork.Repository<OnboardingInstance>();
        await instanceRepository.AddAsync(instance, cancellationToken);

        var taskInstanceRepository = unitOfWork.Repository<OnboardingTaskInstance>();

        foreach (var templateTask in templateTasks)
        {
            var taskInstance = OnboardingTaskInstance.Create(
                instance.Id, templateTask.TaskName, templateTask.Description, templateTask.OwnerRole,
                startedOn.AddDays(templateTask.DueDaysFromStart), templateTask.IsMandatory, templateTask.RequiredEvidence,
                templateTask.Sequence);

            await taskInstanceRepository.AddAsync(taskInstance, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(instance.Id);
    }
}
