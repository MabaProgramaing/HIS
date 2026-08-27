using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ComplianceExceptionTests
{
    [Fact]
    public void Create_Valid_StartsActive()
    {
        var exception = CreateValidException();

        Assert.Equal(ComplianceExceptionStatus.Active, exception.Status);
    }

    [Fact]
    public void Create_WithEmptyRequirement_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ComplianceException.Create(
                " ", "Reason", Guid.NewGuid(), null, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void Create_WithEmptyApprover_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ComplianceException.Create(
                "Nurse staffing ratio", "Reason", Guid.Empty, null, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void Create_WithExpirationBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ComplianceException.Create(
                "Nurse staffing ratio", "Reason", Guid.NewGuid(), null, null, new DateOnly(2026, 3, 1), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Revoke_FromActive_MovesToRevoked()
    {
        var exception = CreateValidException();

        exception.Revoke("No longer needed", DateTimeOffset.UtcNow);

        Assert.Equal(ComplianceExceptionStatus.Revoked, exception.Status);
        Assert.Equal("No longer needed", exception.RevocationReason);
        Assert.NotNull(exception.RevokedAt);
    }

    [Fact]
    public void Revoke_WithEmptyReason_Throws()
    {
        var exception = CreateValidException();

        Assert.Throws<ArgumentException>(() => exception.Revoke(" ", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Revoke_WhenAlreadyRevoked_Throws()
    {
        var exception = CreateValidException();
        exception.Revoke("No longer needed", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => exception.Revoke("Again", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkExpired_FromActive_MovesToExpired()
    {
        var exception = CreateValidException();

        exception.MarkExpired();

        Assert.Equal(ComplianceExceptionStatus.Expired, exception.Status);
    }

    [Fact]
    public void MarkExpired_WhenAlreadyRevoked_Throws()
    {
        var exception = CreateValidException();
        exception.Revoke("No longer needed", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => exception.MarkExpired());
    }

    private static ComplianceException CreateValidException() =>
        ComplianceException.Create(
            "Nurse-to-patient staffing ratio", "Temporary regional nursing shortage", Guid.NewGuid(),
            "Reduced coverage on night shift", "Charge nurse monitors acuity hourly",
            new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1));
}
