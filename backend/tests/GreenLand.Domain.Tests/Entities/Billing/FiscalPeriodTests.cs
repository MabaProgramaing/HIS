using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class FiscalPeriodTests
{
    private static FiscalPeriod CreateOpenPeriod() =>
        FiscalPeriod.Create(Guid.NewGuid(), "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

    [Fact]
    public void Create_StartsOpenAndAcceptsPostings()
    {
        var period = CreateOpenPeriod();

        Assert.Equal(FiscalPeriodStatus.Open, period.Status);
        Assert.True(period.CanAcceptPostings);
    }

    [Fact]
    public void Close_ThenLock_Succeeds()
    {
        var period = CreateOpenPeriod();

        period.Close();
        Assert.False(period.CanAcceptPostings);

        period.Lock();
        Assert.Equal(FiscalPeriodStatus.Locked, period.Status);
    }

    [Fact]
    public void Lock_WithoutClosingFirst_Throws()
    {
        var period = CreateOpenPeriod();

        Assert.Throws<InvalidOperationException>(() => period.Lock());
    }

    [Fact]
    public void Reopen_FromClosed_ReturnsToOpen()
    {
        var period = CreateOpenPeriod();
        period.Close();

        period.Reopen();

        Assert.Equal(FiscalPeriodStatus.Open, period.Status);
        Assert.True(period.CanAcceptPostings);
    }

    [Fact]
    public void Reopen_FromLocked_Throws()
    {
        var period = CreateOpenPeriod();
        period.Close();
        period.Lock();

        Assert.Throws<InvalidOperationException>(() => period.Reopen());
    }

    [Fact]
    public void Create_WithEndDateBeforeStartDate_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            FiscalPeriod.Create(Guid.NewGuid(), "January", new DateOnly(2026, 1, 31), new DateOnly(2026, 1, 1)));
    }
}
