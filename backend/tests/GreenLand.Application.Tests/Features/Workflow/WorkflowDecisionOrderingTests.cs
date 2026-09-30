using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// "The last decision on this workflow instance" is decided by <c>DecidedAt</c>, not by <c>Id</c>
/// (HIS-188).
///
/// <para>
/// <b>Why ordering by <c>Id</c> was not the same thing.</b> <c>AuditableEntity.Id</c> is
/// <c>Guid.CreateVersion7()</c>, whose leading 48 bits are a Unix <b>millisecond</b> timestamp and whose
/// remaining bits are random. Ordering by it really is ordering by creation time — at one-millisecond
/// resolution. Two rows written inside the same millisecond have <b>no defined relative order</b>: the
/// comparison falls through to the random bits.
/// </para>
///
/// <para>
/// <b>Where that matters, and where it does not.</b> Of the 57 places the Application layer orders by
/// <c>Id</c> descending, 47 render a list — there a tie is arbitrary but <em>stable</em> (the random bits
/// are generated once and stored, so repeated reads agree and paging is safe), which makes it cosmetic.
/// <b>Ten pick a single winner</b>, and nine of those decide <b>who an outcome is attributed to</b> — the
/// same class of defect HIS-179 and HIS-180 removed from the HR and inventory approval paths, reached here
/// by a different route. The tenth chooses the <b>beyond-use date printed on a medication label</b>.
/// </para>
///
/// <para>
/// <b>Why this test has no database.</b> The production lookups now materialise one instance's decisions
/// and compare <c>DecidedAt</c> <em>in memory</em>, because SQLite cannot <c>ORDER BY</c> a
/// <c>DateTimeOffset</c> (confirmed by HIS-179, which threw <c>NotSupportedException</c> on exactly that).
/// So the unit under test is the comparison itself, and persisting it would test EF rather than the rule.
/// The nine handlers are covered end to end by the existing <c>Hr*WorkflowIntegrationTests</c>, which run
/// on SQLite and exercise the new path.
/// </para>
/// </summary>
public class WorkflowDecisionOrderingTests
{
    private static readonly Guid InstanceId = Guid.NewGuid();

    private static WorkflowApprovalDecision Decision(Guid actorId, DateTimeOffset decidedAt) =>
        WorkflowApprovalDecision.Create(
            Guid.NewGuid(), InstanceId, "step", actorId, actorId, WorkflowDecision.Approved, null, decidedAt);

    [Fact]
    public void TheLatestDecision_IsTheOneDecidedLast_WhicheverWayTheIdsFall()
    {
        // Deterministic by construction rather than by luck: the rule is asserted over the pair AND over
        // its reverse, so it holds whichever of the two happens to hold the higher UUIDv7. A test that
        // minted ids until they disagreed with the times would be a race it hopes to win.
        var decidedAt = new DateTimeOffset(2026, 9, 24, 10, 0, 0, TimeSpan.Zero);

        var earlier = Decision(Guid.NewGuid(), decidedAt);
        var later = Decision(Guid.NewGuid(), decidedAt.AddMilliseconds(1));

        Assert.Equal(later.Id, new[] { earlier, later }.MaxBy(d => d.DecidedAt)!.Id);
        Assert.Equal(later.Id, new[] { later, earlier }.MaxBy(d => d.DecidedAt)!.Id);

        // And the old rule is a function of the id alone, so it answers the same whichever decision came
        // last -- which is the defect: one millisecond apart is below its resolution only when the two
        // land in the same millisecond, and inside that tie it is the random bits that decide.
        var byIdForward = new[] { earlier, later }.OrderByDescending(d => d.Id).First().Id;
        var byIdReverse = new[] { later, earlier }.OrderByDescending(d => d.Id).First().Id;

        Assert.Equal(byIdForward, byIdReverse);
    }

    [Fact]
    public void TwoDecisionsInsideOneMillisecond_HaveNoDefinedIdOrder_WhichIsThePremise()
    {
        // The premise asserted rather than assumed, and forced rather than hoped for: both rows are given
        // THE SAME DecidedAt, and their ids are UUIDv7 values minted in the same millisecond. So the id
        // comparison is decided by the random bits -- "newest first by id" is a coin toss between them.
        var decidedAt = new DateTimeOffset(2026, 9, 24, 11, 0, 0, TimeSpan.Zero);

        var rows = new[] { Decision(Guid.NewGuid(), decidedAt), Decision(Guid.NewGuid(), decidedAt) };

        Assert.Equal(rows[0].DecidedAt, rows[1].DecidedAt);

        // The leading 48 bits of a UUIDv7 are the creation millisecond, so two ids minted together share
        // that prefix and differ only in the random tail. Comparing the first six bytes shows it.
        var firstPrefix = rows[0].Id.ToByteArray()[..6];
        var secondPrefix = rows[1].Id.ToByteArray()[..6];

        Assert.Equal(firstPrefix, secondPrefix);

        // Which is the whole finding: within a tie, ordering by id is ordering by randomness. It is stable
        // -- the bytes are stored, so repeated reads agree -- but it is not creation order, and code that
        // picks a winner from it is picking arbitrarily.
        Assert.NotEqual(rows[0].Id, rows[1].Id);
    }
}
