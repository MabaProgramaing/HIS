using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;
using GreenLand.Application.Features.Hr.Onboarding.Specifications;
using GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

public sealed class CompleteOnboardingTaskCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider, IPasswordHasher passwordHasher)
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

        // Prechecked as a NAMED failure mirroring the entity guard (HIS-235). RequiredEvidence names what
        // the template demanded -- a signed policy, a copy of a licence -- and nothing checked it, so the
        // field was documentation rather than a rule. The message repeats what is required, because a bare
        // "evidence is required" leaves the caller guessing which evidence.
        if (!string.IsNullOrWhiteSpace(task.RequiredEvidence) && string.IsNullOrWhiteSpace(request.EvidenceNote))
        {
            return Result.Failure(Error.Validation(
                "OnboardingTask.EvidenceRequired",
                $"This task requires evidence ({task.RequiredEvidence})."));
        }

        var completedBy = currentUser.Username ?? "system";
        var now = dateTimeProvider.UtcNow;

        task.Complete(completedBy, now, request.EvidenceNote);
        taskRepository.Update(task);

        var instanceRepository = unitOfWork.Repository<OnboardingInstance>();

        var instance = await instanceRepository.GetByIdAsync(task.InstanceId, cancellationToken);

        var onboardingJustCompleted = false;

        if (instance is not null && instance.Status == OnboardingInstanceStatus.InProgress)
        {
            var siblingTasks = await taskRepository.ListAsync(new OnboardingTaskInstancesByInstanceIdSpec(instance.Id), cancellationToken);

            var allDone = siblingTasks.All(t =>
                t.Id == task.Id || t.Status is OnboardingTaskStatus.Completed or OnboardingTaskStatus.Skipped);

            if (allDone)
            {
                instance.Complete(now);
                instanceRepository.Update(instance);
                onboardingJustCompleted = true;
            }
        }

        if (onboardingJustCompleted && request.ProvisionUserAccount)
        {
            var provisionResult = await ProvisionUserAccountAsync(instance!.EmployeeId, request, cancellationToken);

            if (provisionResult.IsFailure)
                return provisionResult;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <summary>
    /// Runs entirely before this handler's own <see cref="IUnitOfWork.SaveChangesAsync"/> call, and
    /// every failure path here (including inside <see cref="CreateAppUserCommandHandler"/>) returns
    /// before that handler's own save -- so a provisioning failure leaves nothing persisted, including
    /// the task/instance completion above, without needing an explicit transaction wrapper.
    /// </summary>
    private async Task<Result> ProvisionUserAccountAsync(Guid employeeId, CompleteOnboardingTaskCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{employeeId}' was not found."));

        if (employee.UserId is not null)
            return Result.Failure(Error.Conflict("Employee.AlreadyLinked", "This employee already has a linked user account."));

        var email = employee.WorkEmail ?? employee.PersonalEmail;

        if (email is null)
        {
            return Result.Failure(Error.Validation(
                "Employee.NoEmailOnFile", "This employee has no work or personal email on file; cannot provision an account."));
        }

        var createUserHandler = new CreateAppUserCommandHandler(unitOfWork, passwordHasher);

        var createResult = await createUserHandler.Handle(
            new CreateAppUserCommand(
                request.UserAccountUsername!, request.UserAccountPassword!, employee.Name.FirstName, employee.Name.LastName, email,
                employee.MobileNumber ?? employee.PhoneNumber, [LinkEmployeeUserAccountCommandHandler.EssBaselineRoleName]),
            cancellationToken);

        if (createResult.IsFailure)
            return Result.Failure(createResult.Errors);

        employee.LinkUserAccount(createResult.Value);
        unitOfWork.Repository<Employee>().Update(employee);

        return Result.Success();
    }
}
