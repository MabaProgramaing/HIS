using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

/// <summary>
/// A mandatory onboarding task may be skipped and has to say why; a task that demands evidence cannot be
/// completed without it (HIS-235).
///
/// <para>
/// <b>What was wrong.</b> <c>EmployeeActivationGate</c> refuses activation while a mandatory task is
/// <c>Pending</c> or <c>InProgress</c> — and <see cref="OnboardingTaskStatus"/> has <b>four</b> members, so a
/// <c>Skipped</c> mandatory task satisfied the gate. Skipping was unguarded at all three layers: the entity
/// never looked at <c>IsMandatory</c>, the handler checked only existence and status, and the validator's two
/// rules left the reason <b>optional</b>. So a mandatory task could be skipped with no reason recorded at all
/// and the employee then activated — and since both handlers treat <c>Skipped</c> as done when computing
/// <c>allDone</c>, skipping everything reported the onboarding <c>Completed</c>.
/// </para>
///
/// <para>
/// <b>A port, and the shape is not the obvious one.</b> <c>PreparationSafetyCheck</c> states the same hazard
/// one module over — <i>"Not applicable on a mandatory containment control is how a control gets skipped
/// quietly; it has to say why"</i> — and enforces a reason rather than forbidding the act. Forbidding the skip
/// would be wrong here for the same reason: an internal transfer genuinely does not need a new ID badge, which
/// is why <c>Skip</c> exists. <b>It may be skipped, and it must say why.</b>
/// </para>
/// </summary>
public class OnboardingSkipGuardTests
{
    private static readonly DateOnly Due = new(2026, 6, 30);
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static OnboardingTaskInstance Task(bool isMandatory, string? requiredEvidence = null) =>
        OnboardingTaskInstance.Create(
            Guid.CreateVersion7(), "Sign the information-security policy", null, "HR",
            Due, isMandatory, requiredEvidence, sequence: 1);

    // ---- skipping ----------------------------------------------------------------------------------

    [Fact]
    public void AMandatoryTask_CannotBeSkippedWithoutAReason()
    {
        var task = Task(isMandatory: true);

        var refused = Assert.Throws<ArgumentException>(() => task.Skip("hr.clerk", Now, null));

        Assert.Contains("requires a reason", refused.Message, StringComparison.Ordinal);

        // Refused means refused: still Pending, so a caller that swallowed the exception could not leave the
        // task in a state the activation gate would wave through.
        Assert.Equal(OnboardingTaskStatus.Pending, task.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankReasonIsNoReason(string reason)
    {
        // Whitespace is the obvious way past a "not null" check, and the pharmacy precedent uses
        // IsNullOrWhiteSpace for exactly this.
        var task = Task(isMandatory: true);

        Assert.Throws<ArgumentException>(() => task.Skip("hr.clerk", Now, reason));
    }

    [Fact]
    public void AMandatoryTask_CanBeSkippedWithAReason()
    {
        // The case Skip exists for, and the reason forbidding the skip would have been the wrong fix.
        var task = Task(isMandatory: true);

        task.Skip("hr.clerk", Now, "Internal transfer: the existing ID badge stays valid.");

        Assert.Equal(OnboardingTaskStatus.Skipped, task.Status);
        Assert.Equal("Internal transfer: the existing ID badge stays valid.", task.EvidenceNote);
    }

    [Fact]
    public void ANonMandatoryTask_CanStillBeSkippedWithNoReason()
    {
        // The control. A guard that demanded a reason for every skip would pass the tests above and make
        // optional tasks as onerous as mandatory ones.
        var task = Task(isMandatory: false);

        task.Skip("hr.clerk", Now, null);

        Assert.Equal(OnboardingTaskStatus.Skipped, task.Status);
        Assert.Null(task.EvidenceNote);
    }

    // ---- completing --------------------------------------------------------------------------------

    [Fact]
    public void ATaskDemandingEvidence_CannotBeCompletedWithoutIt()
    {
        var task = Task(isMandatory: true, requiredEvidence: "Signed policy acknowledgement");

        var refused = Assert.Throws<ArgumentException>(() => task.Complete("hr.clerk", Now, null));

        // The message names what is wanted: "evidence is required" alone leaves the caller guessing which.
        Assert.Contains("Signed policy acknowledgement", refused.Message, StringComparison.Ordinal);
        Assert.Equal(OnboardingTaskStatus.Pending, task.Status);
    }

    [Fact]
    public void ATaskDemandingEvidence_IsCompletedWhenEvidenceIsGiven()
    {
        var task = Task(isMandatory: true, requiredEvidence: "Signed policy acknowledgement");

        task.Complete("hr.clerk", Now, "Scanned copy filed under EMP-001/policies.");

        Assert.Equal(OnboardingTaskStatus.Completed, task.Status);
        Assert.Equal("Scanned copy filed under EMP-001/policies.", task.EvidenceNote);
    }

    [Fact]
    public void ATaskDemandingNoEvidence_IsStillCompletedWithNone()
    {
        // The control for the second guard: most tasks name no evidence and must not become harder to close.
        var task = Task(isMandatory: true);

        task.Complete("hr.clerk", Now, null);

        Assert.Equal(OnboardingTaskStatus.Completed, task.Status);
    }

}
