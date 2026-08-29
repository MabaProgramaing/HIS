using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeActive;

/// <summary>Enforces the mandatory-onboarding gate (spec §10, P1 gap-analysis finding: this handler was
/// previously a bare toggle with no onboarding awareness at all) -- refuses to (re)activate an employee
/// while an in-progress <see cref="OnboardingInstance"/> still has an incomplete
/// <see cref="OnboardingTaskInstance.IsMandatory"/> task, via the shared <see cref="EmployeeActivationGate"/>.
/// A same-day-or-past hire still starts <c>Active</c>/<c>IsActive</c> true immediately from
/// <see cref="Employee.Create"/>, as before -- but a future-dated hire now starts
/// <see cref="EmploymentStatus.PreHire"/>/<c>IsActive</c> false (see <see cref="Employee.MarkAsPreHire"/>)
/// and only reaches this same gate via the daily <c>ActivatePreHireEmployeesJob</c> once the hire date
/// arrives, closing the gap this class's own doc comment previously flagged as a separate, deeper
/// question. This handler stays the one real gate for every other (re)activation too (e.g. reactivating
/// an employee whose onboarding was restarted for re-verification).</summary>
public sealed class SetEmployeeActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetEmployeeActiveCommand, Result>
{
    public async Task<Result> Handle(SetEmployeeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();

        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        if (request.IsActive)
        {
            var hasIncompleteMandatoryTask = await EmployeeActivationGate.HasIncompleteMandatoryOnboardingAsync(dbContext, request.Id, cancellationToken);

            if (hasIncompleteMandatoryTask)
            {
                return Result.Failure(Error.Conflict(
                    "Employee.OnboardingIncomplete",
                    "This employee cannot be activated while a mandatory onboarding task is still pending or in progress."));
            }

            employee.Activate();
        }
        else
        {
            employee.Deactivate();
        }

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
