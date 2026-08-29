using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Employees;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Employees.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) completing the P1
/// gap-analysis "mandatory-onboarding-gate before employee activation" finding: every
/// <see cref="EmploymentStatus.PreHire"/> employee whose <see cref="Employee.HireDate"/> has arrived is
/// activated via <see cref="Employee.ActivateFromPreHire"/> -- but only if the same
/// <see cref="EmployeeActivationGate"/> check <c>SetEmployeeActiveCommandHandler</c> enforces for every
/// other activation passes first. An employee still blocked by an incomplete mandatory onboarding task
/// stays <see cref="EmploymentStatus.PreHire"/> and is simply retried the next day, rather than forcing
/// activation or leaving the hire date silently unhonored.</summary>
public sealed class ActivatePreHireEmployeesJob(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<ActivatePreHireEmployeesJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var duePreHires = await dbContext.Employees
                .Where(e => e.EmploymentStatus == EmploymentStatus.PreHire && e.HireDate <= today)
                .ToListAsync(cancellationToken);

            if (duePreHires.Count == 0)
                return;

            var activated = 0;
            var blocked = 0;

            foreach (var employee in duePreHires)
            {
                var hasIncompleteMandatoryTask =
                    await EmployeeActivationGate.HasIncompleteMandatoryOnboardingAsync(dbContext, employee.Id, cancellationToken);

                if (hasIncompleteMandatoryTask)
                {
                    blocked++;
                    continue;
                }

                employee.ActivateFromPreHire();
                activated++;
            }

            if (activated > 0)
                await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "ActivatePreHireEmployeesJob activated {Activated} employee(s); {Blocked} still blocked by incomplete mandatory onboarding.",
                activated, blocked);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ActivatePreHireEmployeesJob failed.");
        }
    }
}
