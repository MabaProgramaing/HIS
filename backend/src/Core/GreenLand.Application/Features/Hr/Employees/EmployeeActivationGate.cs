using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees;

/// <summary>
/// The mandatory-onboarding gate (spec §10, P1 gap-analysis finding), extracted from
/// <c>SetEmployeeActiveCommandHandler</c> so the same check also applies to the other real activation
/// path: <c>ActivatePreHireEmployeesJob</c> flipping a <see cref="EmploymentStatus.PreHire"/> employee to
/// active once their hire date arrives. Both callers must refuse activation while an in-progress
/// <see cref="OnboardingInstance"/> still has an incomplete mandatory <see cref="OnboardingTaskInstance"/>.
/// </summary>
public static class EmployeeActivationGate
{
    public static async Task<bool> HasIncompleteMandatoryOnboardingAsync(IApplicationDbContext dbContext, Guid employeeId, CancellationToken cancellationToken) =>
        await dbContext.OnboardingInstances.AsNoTracking()
            .Where(i => i.EmployeeId == employeeId && i.Status == OnboardingInstanceStatus.InProgress)
            .Join(dbContext.OnboardingTaskInstances.AsNoTracking(), i => i.Id, t => t.InstanceId, (i, t) => t)
            .AnyAsync(t => t.IsMandatory && (t.Status == OnboardingTaskStatus.Pending || t.Status == OnboardingTaskStatus.InProgress), cancellationToken);
}
