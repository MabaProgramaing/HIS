using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

/// <summary>
/// Correcting a signed record (spec §87). The safeguards that matter are that a request cannot be
/// waved through by its own author, that a rejection has to say why, and that a decision is final.
/// </summary>
public class RecordCorrectionRequestTests
{
    [Fact]
    public void ARequestStartsOpen()
    {
        var request = Request();

        Assert.Equal(RecordCorrectionStatus.Requested, request.Status);
        Assert.Null(request.ReviewedBy);
    }

    [Fact]
    public void TheAuthorCannotReviewTheirOwnRequest()
    {
        var author = Guid.NewGuid();
        var request = Request(author);

        Assert.Throws<InvalidOperationException>(() => request.Approve(author, DateTimeOffset.UtcNow, "Looks fine to me"));
    }

    [Fact]
    public void ARejectionMustSayWhy()
    {
        var request = Request();

        Assert.Throws<ArgumentException>(() => request.Reject(Guid.NewGuid(), DateTimeOffset.UtcNow, "   "));
    }

    [Fact]
    public void ADecisionIsFinal()
    {
        var request = Request();
        var reviewer = Guid.NewGuid();

        request.Approve(reviewer, DateTimeOffset.UtcNow, "Agreed, the laterality is wrong");

        Assert.Equal(RecordCorrectionStatus.Approved, request.Status);
        Assert.Equal(reviewer, request.ReviewedBy);
        Assert.Throws<InvalidOperationException>(() => request.Reject(Guid.NewGuid(), DateTimeOffset.UtcNow, "Changed my mind"));
    }

    [Fact]
    public void OnlyTheRequesterCanWithdrawIt()
    {
        var author = Guid.NewGuid();
        var request = Request(author);

        Assert.Throws<InvalidOperationException>(() => request.Withdraw(Guid.NewGuid()));

        request.Withdraw(author);
        Assert.Equal(RecordCorrectionStatus.Withdrawn, request.Status);
    }

    [Fact]
    public void AWithdrawnRequestIsNoLongerReviewable()
    {
        var author = Guid.NewGuid();
        var request = Request(author);
        request.Withdraw(author);

        Assert.Throws<InvalidOperationException>(() => request.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow, null));
    }

    private static RecordCorrectionRequest Request(Guid? requestedBy = null) =>
        RecordCorrectionRequest.Create(
            Guid.NewGuid(),
            "ClinicalNote",
            Guid.NewGuid(),
            "Operative note, 2026-08-20",
            "The note records a left knee; the operation was on the right",
            "Change the laterality to right",
            requestedBy ?? Guid.NewGuid(),
            DateTimeOffset.UtcNow);
}
