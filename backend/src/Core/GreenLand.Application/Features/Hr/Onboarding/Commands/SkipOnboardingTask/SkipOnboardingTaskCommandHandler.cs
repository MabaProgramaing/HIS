using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.SkipOnboardingTask;

public sealed class SkipOnboardingTaskCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SkipOnboardingTaskCommand, Result>
{
    public async Task<Result> Handle(SkipOnboardingTaskCommand request, CancellationToken cancellationToken)
    {
        var taskRepository = unitOfWork.Repository<OnboardingTaskInstance>();

        var task = await taskRepository.GetByIdAsync(request.Id, cancellationToken);

        if (task is null)
            return Result.Failure(Error.NotFound("OnboardingTask.NotFound", $"Onboarding task '{request.Id}' was not found."));

        if (task.Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            return Result.Failure(Error.Conflict("OnboardingTask.InvalidState", "Only a pending or in-progress task can be skipped."));

        // Prechecked as a NAMED failure mirroring the entity guard (HIS-235), the pattern
        // FileGrievanceCommandHandler documents: the entity is where the rule cannot be bypassed, this is
        // where it becomes a 400 with a code instead of an unhandled ArgumentException and a 500.
        if (task.IsMandatory && string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result.Failure(Error.Validation(
                "OnboardingTask.MandatorySkipNeedsReason",
                "Skipping a mandatory onboarding task requires a reason."));
        }

        var skippedBy = currentUser.Username ?? "system";
        var now = dateTimeProvider.UtcNow;

        task.Skip(skippedBy, now, request.Reason);
        taskRepository.Update(task);

        var instanceRepository = unitOfWork.Repository<OnboardingInstance>();

        var instance = await instanceRepository.GetByIdAsync(task.InstanceId, cancellationToken);

        if (instance is not null && instance.Status == OnboardingInstanceStatus.InProgress)
        {
            var siblingTasks = await taskRepository.ListAsync(new OnboardingTaskInstancesByInstanceIdSpec(instance.Id), cancellationToken);

            var allDone = siblingTasks.All(t =>
                t.Id == task.Id || t.Status is OnboardingTaskStatus.Completed or OnboardingTaskStatus.Skipped);

            if (allDone)
            {
                instance.Complete(now);
                instanceRepository.Update(instance);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
