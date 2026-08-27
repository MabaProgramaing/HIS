using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class WorkAuthorizationTests
{
    private static WorkAuthorization CreateActive() =>
        WorkAuthorization.Create(
            Guid.NewGuid(), WorkAuthorizationType.Visa, "V-1", "Ministry of Interior", "Acme Hospital",
            new DateOnly(2024, 1, 1), new DateOnly(2026, 1, 1), null);

    [Fact]
    public void MarkRenewed_WhenActive_SetsRenewedStatusAndClearsCurrentVersion()
    {
        var workAuthorization = CreateActive();

        workAuthorization.MarkRenewed();

        Assert.Equal(WorkAuthorizationStatus.Renewed, workAuthorization.Status);
        Assert.False(workAuthorization.IsCurrentVersion);
    }

    [Fact]
    public void MarkRenewed_WhenAlreadyRenewed_Throws()
    {
        var workAuthorization = CreateActive();
        workAuthorization.MarkRenewed();

        Assert.Throws<InvalidOperationException>(() => workAuthorization.MarkRenewed());
    }

    [Fact]
    public void MarkRenewed_WhenRevoked_Throws()
    {
        var workAuthorization = CreateActive();
        workAuthorization.Revoke();

        Assert.Throws<InvalidOperationException>(() => workAuthorization.MarkRenewed());
    }

    [Fact]
    public void Revoke_WhenAlreadyRevoked_Throws()
    {
        var workAuthorization = CreateActive();
        workAuthorization.Revoke();

        Assert.Throws<InvalidOperationException>(() => workAuthorization.Revoke());
    }
}
