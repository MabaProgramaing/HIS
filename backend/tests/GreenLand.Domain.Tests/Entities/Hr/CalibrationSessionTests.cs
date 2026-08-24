using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CalibrationSessionTests
{
    [Fact]
    public void Create_Valid_StartsOpen()
    {
        var session = CreateValidSession();

        Assert.Equal(CalibrationSessionStatus.Open, session.Status);
    }

    [Fact]
    public void Close_FromOpen_Succeeds()
    {
        var session = CreateValidSession();

        session.Close(DateTimeOffset.UtcNow);

        Assert.Equal(CalibrationSessionStatus.Closed, session.Status);
        Assert.NotNull(session.ClosedAt);
    }

    [Fact]
    public void Close_WhenAlreadyClosed_Throws()
    {
        var session = CreateValidSession();
        session.Close(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => session.Close(DateTimeOffset.UtcNow));
    }

    private static CalibrationSession CreateValidSession() =>
        CalibrationSession.Create(Guid.NewGuid(), "ICU Dept Calibration", Guid.NewGuid(), DateTimeOffset.UtcNow);
}
