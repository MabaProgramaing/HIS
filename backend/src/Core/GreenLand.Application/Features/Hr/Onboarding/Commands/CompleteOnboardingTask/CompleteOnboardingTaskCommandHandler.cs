using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

public sealed class CompleteOnboardingTaskCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteOnboardingTaskCommand, Result>
{
    public async Task<Result> Handle(CompleteOnboardingTaskCommand request, CancellationToken cancellationToken)
    {
        var taskRepository = unitOfWork.Repository<OnboardingTaskInstance>();

        var task = await taskRepository.GetByIdAsync(request.Id, cancellationToken);

        if (task is null)
            return Result.Failure(Error.NotFound("OnboardingTask.NotFound", $"Onboarding task '{request.Id}' was not found."));

        if (task.Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            return Result.Failure(Error.Conflict("OnboardingTask.InvalidState", "Only a pending or in-progress task can be completed."));

        var completedBy = currentUser.Username ?? "system";
        var now = dateTimeProvider.UtcNow;

        task.Complete(completedBy, now, request.EvidenceNote);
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
