using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeActive;

/// <summary>Enforces the mandatory-onboarding gate (spec §10, P1 gap-analysis finding: this handler was
/// previously a bare toggle with no onboarding awareness at all) -- refuses to (re)activate an employee
/// while an in-progress <see cref="OnboardingInstance"/> still has an incomplete
/// <see cref="OnboardingTaskInstance.IsMandatory"/> task. Deliberately scoped to this one real activation
/// entry point: <see cref="Employee.Create"/> itself still defaults <c>IsActive</c> to true at hire time
/// (a brand-new employee is never routed through this handler on day one), which is a separate, deeper
/// architectural question -- flipping that default would change the meaning of "hired" across the whole
/// employee-creation surface and every workflow that assumes a new hire is immediately usable, not a
/// same-handler fix. This gate is real and load-bearing for every actual (re)activation this handler
/// already governs (e.g. reactivating an employee whose onboarding was restarted for re-verification).</summary>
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
            var hasIncompleteMandatoryTask = await dbContext.OnboardingInstances.AsNoTracking()
                .Where(i => i.EmployeeId == request.Id && i.Status == OnboardingInstanceStatus.InProgress)
                .Join(dbContext.OnboardingTaskInstances.AsNoTracking(), i => i.Id, t => t.InstanceId, (i, t) => t)
                .AnyAsync(t => t.IsMandatory && (t.Status == OnboardingTaskStatus.Pending || t.Status == OnboardingTaskStatus.InProgress), cancellationToken);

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
