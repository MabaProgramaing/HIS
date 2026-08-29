using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Tests.Entities.Emr;

/// <summary>
/// The merge governance rules (spec §3). What matters: nobody waves their own merge through, a
/// rejection says why, execution is only reachable from an approval, and a merged chart can never
/// quietly merge twice.
/// </summary>
public class PatientMergeRequestTests
{
    [Fact]
    public void AMergeIntoItselfIsRefused()
    {
        var id = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            PatientMergeRequest.Create(id, id, "Same person", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void TheRequesterCannotReviewTheirOwnMerge()
    {
        var requester = Guid.NewGuid();
        var merge = Request(requester);

        Assert.Throws<InvalidOperationException>(() => merge.Approve(requester, DateTimeOffset.UtcNow, null));
    }

    [Fact]
    public void ARejectionMustSayWhy()
    {
        var merge = Request();

        Assert.Throws<ArgumentException>(() => merge.Reject(Guid.NewGuid(), DateTimeOffset.UtcNow, "  "));
    }

    [Fact]
    public void ExecutionIsOnlyReachableFromAnApproval()
    {
        var merge = Request();

        Assert.Throws<InvalidOperationException>(() =>
            merge.MarkExecuted(Guid.NewGuid(), DateTimeOffset.UtcNow, "{}"));

        merge.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow, "Verified same person");
        merge.MarkExecuted(Guid.NewGuid(), DateTimeOffset.UtcNow, "{\"Encounter\":3}");

        Assert.Equal(PatientMergeStatus.Executed, merge.Status);
        Assert.Contains("Encounter", merge.ExecutionSummary);
    }

    [Fact]
    public void OnlyTheRequesterCanWithdraw()
    {
        var requester = Guid.NewGuid();
        var merge = Request(requester);

        Assert.Throws<InvalidOperationException>(() => merge.Withdraw(Guid.NewGuid()));

        merge.Withdraw(requester);
        Assert.Equal(PatientMergeStatus.Withdrawn, merge.Status);
    }

    [Fact]
    public void AMergedChartRefusesASecondMergeAndPointsAtItsTarget()
    {
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        var target = Guid.NewGuid();

        patient.MarkMergedInto(target);

        Assert.Equal(target, patient.MergedIntoPatientId);
        Assert.False(patient.IsActive);
        Assert.Throws<InvalidOperationException>(() => patient.MarkMergedInto(Guid.NewGuid()));
    }

    private static PatientMergeRequest Request(Guid? requestedBy = null) =>
        PatientMergeRequest.Create(
            Guid.NewGuid(), Guid.NewGuid(), "Duplicate registration", requestedBy ?? Guid.NewGuid(), DateTimeOffset.UtcNow);
}
