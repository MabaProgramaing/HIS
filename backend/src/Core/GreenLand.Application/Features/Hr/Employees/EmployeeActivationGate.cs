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
///
/// <para>
/// <b>A SKIPPED mandatory task satisfies this gate, and as of HIS-235 that is a decision rather than an
/// omission.</b> <see cref="OnboardingTaskStatus"/> has four members and this predicate names two of them, so
/// the previous reading — that <c>Skipped</c> counted as done — was true by what the list left out. It now
/// says so explicitly, and the reason is that <b>the skip became accountable in the same change</b>:
/// <c>OnboardingTaskInstance.Skip</c> refuses a mandatory task without a reason, so a skipped mandatory task
/// is now a recorded, justified act by somebody holding <c>hr:onboarding:write</c>, with an actor and a
/// timestamp — not an absence.
/// </para>
///
/// <para>
/// <b>Why that is the right answer rather than the convenient one.</b> This gate exists to stop an employee
/// going active while onboarding work is <i>unattended</i>. It is not an override of a documented decision,
/// and it should not become one: <c>Skip</c> exists because some mandatory tasks genuinely do not apply — an
/// internal transfer needs no new ID badge — and blocking activation on a skip would make <c>Skip</c>
/// unusable for exactly the tasks it was written for, leaving the only route a false <c>Complete</c>. That
/// would trade a recorded exception for a lie.
/// </para>
///
/// <para>
/// <b>What this means for the word "mandatory":</b> it means <i>somebody must deal with this and say what
/// they did</i>, not <i>this can never be waived</i>. Before HIS-235 that reading was indefensible, because a
/// skip needed no reason and the waiver was silent. It is defensible now, and it is defensible only because
/// of that guard — if the reason requirement is ever removed, this decision has to be revisited with it.
/// </para>
/// </summary>
public static class EmployeeActivationGate
{
    /// <summary>
    /// The statuses that leave a task still open. Named as a set so the two the gate ignores —
    /// <see cref="OnboardingTaskStatus.Completed"/> and <see cref="OnboardingTaskStatus.Skipped"/> — are
    /// visibly excluded rather than merely absent from a boolean expression.
    /// </summary>
    public static bool IsStillOpen(OnboardingTaskStatus status) =>
        status is OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress;

    public static async Task<bool> HasIncompleteMandatoryOnboardingAsync(IApplicationDbContext dbContext, Guid employeeId, CancellationToken cancellationToken) =>
        await dbContext.OnboardingInstances.AsNoTracking()
            .Where(i => i.EmployeeId == employeeId && i.Status == OnboardingInstanceStatus.InProgress)
            .Join(dbContext.OnboardingTaskInstances.AsNoTracking(), i => i.Id, t => t.InstanceId, (i, t) => t)
            // Kept as an inline predicate rather than calling IsStillOpen: this has to translate to SQL, and
            // a method call in the expression tree would not. The two must agree, which is what
            // OnboardingActivationGateStatusTests.TheHelperAndTheQueryPredicateAgree asserts.
            .AnyAsync(t => t.IsMandatory && (t.Status == OnboardingTaskStatus.Pending || t.Status == OnboardingTaskStatus.InProgress), cancellationToken);
}
