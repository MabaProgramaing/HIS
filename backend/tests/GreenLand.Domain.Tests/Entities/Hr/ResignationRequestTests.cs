using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ResignationRequestTests
{
    [Fact]
    public void Submit_SetsStatusSubmitted()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), "Relocating");

        Assert.Equal(ResignationRequestStatus.Submitted, request.Status);
        Assert.Equal("Relocating", request.Reason);
    }

    [Fact]
    public void Submit_WithEmptyEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() => ResignationRequest.Submit(Guid.Empty, new DateOnly(2026, 6, 1), null));
    }

    [Fact]
    public void Acknowledge_WhenSubmitted_SetsStatusAcknowledged()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), null);

        request.Acknowledge("Understood, thank you.");

        Assert.Equal(ResignationRequestStatus.Acknowledged, request.Status);
        Assert.Equal("Understood, thank you.", request.DecisionComments);
    }

    [Fact]
    public void Acknowledge_WhenNotSubmitted_Throws()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), null);
        request.Acknowledge(null);

        Assert.Throws<InvalidOperationException>(() => request.Acknowledge(null));
    }

    [Fact]
    public void Reject_WhenSubmitted_SetsStatusRejected()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), null);

        request.Reject("Please discuss with your manager first.");

        Assert.Equal(ResignationRequestStatus.Rejected, request.Status);
    }

    [Fact]
    public void MarkProcessed_WhenAcknowledged_SetsStatusProcessedAndOffboardingCaseId()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), null);
        request.Acknowledge(null);
        var offboardingCaseId = Guid.NewGuid();

        request.MarkProcessed(offboardingCaseId);

        Assert.Equal(ResignationRequestStatus.Processed, request.Status);
        Assert.Equal(offboardingCaseId, request.OffboardingCaseId);
    }

    [Fact]
    public void MarkProcessed_WhenNotAcknowledged_Throws()
    {
        var request = ResignationRequest.Submit(Guid.NewGuid(), new DateOnly(2026, 6, 1), null);

        Assert.Throws<InvalidOperationException>(() => request.MarkProcessed(Guid.NewGuid()));
    }
}
