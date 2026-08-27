using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class CycleCountTests
{
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static CycleCount CreateCycleCount(string? notes = null) =>
        CycleCount.Create(id => $"CC-{id}", WarehouseId, DateOnly.FromDateTime(DateTime.UtcNow), notes);

    [Fact]
    public void Create_ValidInput_StartsPlannedWithNoLines()
    {
        var cycleCount = CreateCycleCount();

        Assert.Equal(CycleCountStatus.Planned, cycleCount.Status);
        Assert.Empty(cycleCount.Lines);
        Assert.Equal(WarehouseId, cycleCount.WarehouseId);
        Assert.False(string.IsNullOrWhiteSpace(cycleCount.Number));
    }

    [Fact]
    public void Create_EmptyWarehouse_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CycleCount.Create(id => $"CC-{id}", Guid.Empty, DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Fact]
    public void Create_BlankNumberFromFactory_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CycleCount.Create(_ => "  ", WarehouseId, DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Fact]
    public void Create_TrimsNotes()
    {
        var cycleCount = CreateCycleCount("  some notes  ");

        Assert.Equal("some notes", cycleCount.Notes);
    }

    [Fact]
    public void Create_BlankNotes_BecomesNull()
    {
        var cycleCount = CreateCycleCount("   ");

        Assert.Null(cycleCount.Notes);
    }

    [Fact]
    public void AddLine_ValidInput_AddsLine()
    {
        var cycleCount = CreateCycleCount();
        var itemId = Guid.NewGuid();

        cycleCount.AddLine(itemId, 10m);

        Assert.Single(cycleCount.Lines);
        Assert.Equal(itemId, cycleCount.Lines.First().ItemId);
        Assert.Equal(10m, cycleCount.Lines.First().ExpectedQuantity);
        Assert.Null(cycleCount.Lines.First().CountedQuantity);
    }

    [Fact]
    public void AddLine_NegativeExpectedQuantity_Throws()
    {
        var cycleCount = CreateCycleCount();

        Assert.Throws<ArgumentOutOfRangeException>(() => cycleCount.AddLine(Guid.NewGuid(), -1m));
    }

    [Fact]
    public void AddLine_ZeroExpectedQuantity_Allowed()
    {
        var cycleCount = CreateCycleCount();

        cycleCount.AddLine(Guid.NewGuid(), 0m);

        Assert.Single(cycleCount.Lines);
    }

    [Fact]
    public void Start_FromPlanned_MovesToInProgress()
    {
        var cycleCount = CreateCycleCount();

        cycleCount.Start(false);

        Assert.Equal(CycleCountStatus.InProgress, cycleCount.Status);
    }

    [Fact]
    public void Start_NotPlanned_Throws()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.Start(false);

        Assert.Throws<InvalidOperationException>(() => cycleCount.Start(false));
    }

    [Fact]
    public void Start_Resnapshot_UpdatesExpectedQuantities()
    {
        var cycleCount = CreateCycleCount();
        var itemId = Guid.NewGuid();
        cycleCount.AddLine(itemId, 10m);

        cycleCount.Start(true, _ => 25m);

        Assert.Equal(25m, cycleCount.Lines.First().ExpectedQuantity);
    }

    [Fact]
    public void Start_ResnapshotWithoutLookup_Throws()
    {
        var cycleCount = CreateCycleCount();

        Assert.Throws<ArgumentNullException>(() => cycleCount.Start(true));
    }

    [Fact]
    public void RecordCount_WhileInProgress_SetsCountedQuantity()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);
        cycleCount.Start(false);

        var lineId = cycleCount.Lines.First().Id;
        cycleCount.RecordCount(lineId, 8m);

        Assert.Equal(8m, cycleCount.Lines.First().CountedQuantity);
        Assert.Equal(-2m, cycleCount.Lines.First().Variance);
    }

    [Fact]
    public void RecordCount_WhilePlanned_Throws()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);

        Assert.Throws<InvalidOperationException>(() => cycleCount.RecordCount(cycleCount.Lines.First().Id, 8m));
    }

    [Fact]
    public void RecordCount_UnknownLine_Throws()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);
        cycleCount.Start(false);

        Assert.Throws<ArgumentException>(() => cycleCount.RecordCount(Guid.NewGuid(), 8m));
    }

    [Fact]
    public void Complete_AllLinesCounted_MovesToCompleted()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 8m);

        cycleCount.Complete();

        Assert.Equal(CycleCountStatus.Completed, cycleCount.Status);
    }

    [Fact]
    public void Complete_WithUncountedLine_Throws()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);
        cycleCount.AddLine(Guid.NewGuid(), 5m);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 8m);

        Assert.Throws<InvalidOperationException>(() => cycleCount.Complete());
        Assert.Equal(CycleCountStatus.InProgress, cycleCount.Status);
    }

    [Fact]
    public void Complete_WhilePlanned_Throws()
    {
        var cycleCount = CreateCycleCount();

        Assert.Throws<InvalidOperationException>(() => cycleCount.Complete());
    }

    [Theory]
    [InlineData(CycleCountStatus.Planned)]
    [InlineData(CycleCountStatus.InProgress)]
    public void Cancel_FromPlannedOrInProgress_MovesToCancelled(CycleCountStatus status)
    {
        var cycleCount = CreateCycleCount();

        if (status == CycleCountStatus.InProgress)
            cycleCount.Start(false);

        cycleCount.Cancel();

        Assert.Equal(CycleCountStatus.Cancelled, cycleCount.Status);
    }

    [Fact]
    public void Cancel_WhenCompleted_Throws()
    {
        var cycleCount = CreateCycleCount();
        cycleCount.AddLine(Guid.NewGuid(), 10m);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 10m);
        cycleCount.Complete();

        Assert.Throws<InvalidOperationException>(() => cycleCount.Cancel());
    }
}
