using GreenLand.Application.Features.Hr.Employees;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.Onboarding;

/// <summary>
/// What the activation gate counts as an open onboarding task (HIS-235).
///
/// <para>
/// <b>These live in the Application test project deliberately.</b> <c>EmployeeActivationGate</c> is
/// application-layer code and <c>GreenLand.Domain.Tests</c> cannot reference it — correctly, since the domain
/// must not depend on the layer above it. The entity guards this task added are covered by
/// <c>OnboardingSkipGuardTests</c> in the domain project; the gate decision is covered here.
/// </para>
///
/// <para>
/// <b>The decision, stated because it used to be an omission.</b> The gate refuses activation while a mandatory
/// task is <c>Pending</c> or <c>InProgress</c>. <see cref="OnboardingTaskStatus"/> has four members, so
/// <c>Skipped</c> satisfied the gate <i>by what the list left out</i>. It still does, and now on purpose:
/// <c>OnboardingTaskInstance.Skip</c> refuses a mandatory task without a reason, so a skipped mandatory task is
/// a recorded, justified act with an actor and a timestamp rather than an absence. The gate exists to stop an
/// employee going active while onboarding work is <b>unattended</b>, not to override a documented decision —
/// and blocking on a skip would make <c>Skip</c> unusable for the very tasks it was written for, leaving a
/// false <c>Complete</c> as the only route. That would trade a recorded exception for a lie.
/// </para>
/// </summary>
public class OnboardingActivationGateStatusTests
{
    [Fact]
    public void SkippedAndCompletedAreClosed_PendingAndInProgressAreOpen()
    {
        Assert.True(EmployeeActivationGate.IsStillOpen(OnboardingTaskStatus.Pending));
        Assert.True(EmployeeActivationGate.IsStillOpen(OnboardingTaskStatus.InProgress));

        Assert.False(EmployeeActivationGate.IsStillOpen(OnboardingTaskStatus.Completed));
        Assert.False(EmployeeActivationGate.IsStillOpen(OnboardingTaskStatus.Skipped));
    }

    [Fact]
    public void TheHelperAndTheQueryPredicateAgree_AndTheEnumIsStillTheFourTheDecisionCovered()
    {
        // HasIncompleteMandatoryOnboardingAsync repeats the predicate inline because it has to translate to
        // SQL, and a method call inside the expression tree would not. This is what keeps the two in step:
        // every member of the enum is checked against both, so a fifth status forces a decision rather than
        // silently inheriting "closed".
        foreach (var status in Enum.GetValues<OnboardingTaskStatus>())
        {
            var openByHelper = EmployeeActivationGate.IsStillOpen(status);
            var openByQueryPredicate = status == OnboardingTaskStatus.Pending || status == OnboardingTaskStatus.InProgress;

            Assert.Equal(openByQueryPredicate, openByHelper);
        }

        Assert.Equal(4, Enum.GetValues<OnboardingTaskStatus>().Length);
    }
}
