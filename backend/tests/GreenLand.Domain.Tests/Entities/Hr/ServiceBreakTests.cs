using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ServiceBreakTests
{
    private static readonly DateOnly BreakStart = new(2026, 1, 1);
    private static readonly DateOnly BreakEnd = new(2026, 3, 1);

    [Fact]
    public void Create_Valid_SetsFields()
    {
        var serviceBreak = ServiceBreak.Create(
            Guid.NewGuid(), BreakStart, BreakEnd, "Rehire gap", true, true, true, true);

        Assert.Equal(BreakStart, serviceBreak.BreakStart);
        Assert.Equal(BreakEnd, serviceBreak.BreakEnd);
        Assert.True(serviceBreak.CountsAgainstEndOfService);
    }

    [Fact]
    public void Create_WithEmptyEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ServiceBreak.Create(Guid.Empty, BreakStart, BreakEnd, "Reason", true, true, true, true));
    }

    [Fact]
    public void Create_WithEmptyReason_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ServiceBreak.Create(Guid.NewGuid(), BreakStart, BreakEnd, " ", true, true, true, true));
    }

    [Fact]
    public void Create_WithBreakEndBeforeBreakStart_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ServiceBreak.Create(Guid.NewGuid(), BreakEnd, BreakStart, "Reason", true, true, true, true));
    }

    [Fact]
    public void Create_WithNullBreakEnd_LeavesBreakOpen()
    {
        var serviceBreak = ServiceBreak.Create(Guid.NewGuid(), BreakStart, null, "Unpaid leave of absence", false, false, true, true);

        Assert.Null(serviceBreak.BreakEnd);
    }

    [Fact]
    public void Close_OnOpenBreak_SetsBreakEnd()
    {
        var serviceBreak = ServiceBreak.Create(Guid.NewGuid(), BreakStart, null, "Unpaid leave of absence", false, false, true, true);

        serviceBreak.Close(BreakEnd);

        Assert.Equal(BreakEnd, serviceBreak.BreakEnd);
    }

    [Fact]
    public void Close_WhenAlreadyClosed_Throws()
    {
        var serviceBreak = ServiceBreak.Create(Guid.NewGuid(), BreakStart, BreakEnd, "Reason", true, true, true, true);

        Assert.Throws<InvalidOperationException>(() => serviceBreak.Close(BreakEnd.AddDays(10)));
    }

    [Fact]
    public void Close_WithEndBeforeStart_Throws()
    {
        var serviceBreak = ServiceBreak.Create(Guid.NewGuid(), BreakStart, null, "Reason", true, true, true, true);

        Assert.Throws<ArgumentException>(() => serviceBreak.Close(BreakStart.AddDays(-1)));
    }
}
