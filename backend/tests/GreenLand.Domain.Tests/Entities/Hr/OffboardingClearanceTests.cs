using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class OffboardingClearanceTests
{
    [Fact]
    public void Create_Valid_StartsPending()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.AssetReturn);

        Assert.Equal(OffboardingClearanceStatus.Pending, clearance.Status);
        Assert.True(clearance.IsOpen);
    }

    [Fact]
    public void Create_WithEmptyCaseId_Throws()
    {
        Assert.Throws<ArgumentException>(() => OffboardingClearance.Create(Guid.Empty, OffboardingClearanceArea.AssetReturn));
    }

    [Fact]
    public void Complete_FromPending_MovesToComplete()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.AssetReturn);

        clearance.Complete("HR Admin", "All assets returned", DateTimeOffset.UtcNow);

        Assert.Equal(OffboardingClearanceStatus.Complete, clearance.Status);
        Assert.False(clearance.IsOpen);
        Assert.Equal("HR Admin", clearance.CompletedBy);
    }

    [Fact]
    public void Complete_WithEmptyCompletedBy_Throws()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.AssetReturn);

        Assert.Throws<ArgumentException>(() => clearance.Complete(" ", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_WhenNotPending_Throws()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.AssetReturn);
        clearance.Complete("HR Admin", null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => clearance.Complete("HR Admin", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Waive_FromPending_MovesToWaived()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.PharmacyClearance);

        clearance.Waive("HR Admin", "No pharmacy access ever granted", DateTimeOffset.UtcNow);

        Assert.Equal(OffboardingClearanceStatus.Waived, clearance.Status);
        Assert.False(clearance.IsOpen);
    }

    [Fact]
    public void Waive_WithEmptyReason_Throws()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.PharmacyClearance);

        Assert.Throws<ArgumentException>(() => clearance.Waive("HR Admin", " ", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Waive_WhenAlreadyComplete_Throws()
    {
        var clearance = OffboardingClearance.Create(Guid.NewGuid(), OffboardingClearanceArea.PharmacyClearance);
        clearance.Complete("HR Admin", null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => clearance.Waive("HR Admin", "Not needed", DateTimeOffset.UtcNow));
    }
}
