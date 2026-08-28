using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class PickListTests
{
    private static readonly Guid RequisitionId = Guid.NewGuid();
    private static readonly Guid WarehouseId = Guid.NewGuid();
    private static readonly Guid SuggestedLotId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 8, 28, 12, 0, 0, TimeSpan.Zero);

    private static PickList CreatePickList() =>
        PickList.Create(id => $"PCK-{id}", RequisitionId, WarehouseId);

    private static (PickList PickList, Guid LineId) WithLine(decimal requestedQuantity = 10m) =>
        CreatePickList() is var pickList
            ? (pickList, pickList.AddLine(Guid.NewGuid(), Guid.NewGuid(), requestedQuantity, SuggestedLotId, "LOT-A", new DateOnly(2027, 1, 31)).Id)
            : default;

    [Fact]
    public void Create_StartsOpen()
    {
        var pickList = CreatePickList();

        Assert.Equal(PickListStatus.Open, pickList.Status);
        Assert.Empty(pickList.Lines);
    }

    [Fact]
    public void ConfirmPick_FullQuantity_MarksThePickComplete()
    {
        var (pickList, lineId) = WithLine(10m);

        pickList.ConfirmPick(lineId, 10m, SuggestedLotId, "LOT-A", new DateOnly(2027, 1, 31), null, null);

        var line = pickList.Lines.First();
        Assert.Equal(PickLineStatus.Picked, line.Status);
        Assert.False(line.IsLotOverride);
    }

    [Fact]
    public void ConfirmPick_LessThanRequested_IsPartiallyPicked()
    {
        var (pickList, lineId) = WithLine(10m);

        pickList.ConfirmPick(lineId, 6m, SuggestedLotId, "LOT-A", null, null, null);

        Assert.Equal(PickLineStatus.PartiallyPicked, pickList.Lines.First().Status);
    }

    [Fact]
    public void ConfirmPick_MoreThanRequested_Throws()
    {
        var (pickList, lineId) = WithLine(10m);

        Assert.Throws<InvalidOperationException>(() =>
            pickList.ConfirmPick(lineId, 12m, SuggestedLotId, "LOT-A", null, null, null));
    }

    [Fact]
    public void ConfirmPick_ADifferentLot_IsFlaggedAsAnOverride()
    {
        var (pickList, lineId) = WithLine();
        var otherLot = Guid.NewGuid();

        pickList.ConfirmPick(lineId, 10m, otherLot, "LOT-B", null, null, "Suggested lot was damaged.");

        var line = pickList.Lines.First();
        Assert.True(line.IsLotOverride);
        Assert.Equal("Suggested lot was damaged.", line.OverrideReason);
    }

    [Fact]
    public void MarkLineUnavailable_RecordsTheReasonAndZeroesThePick()
    {
        var (pickList, lineId) = WithLine();

        pickList.MarkLineUnavailable(lineId, "Shelf empty.");

        var line = pickList.Lines.First();
        Assert.Equal(PickLineStatus.Unavailable, line.Status);
        Assert.Equal(0m, line.PickedQuantity);
        Assert.Equal("Shelf empty.", line.UnavailableReason);
    }

    [Fact]
    public void MarkLineUnavailable_WithoutAReason_Throws()
    {
        var (pickList, lineId) = WithLine();

        Assert.Throws<ArgumentException>(() => pickList.MarkLineUnavailable(lineId, "  "));
    }

    [Fact]
    public void Complete_WithAPendingLine_Throws()
    {
        var pickList = CreatePickList();
        var first = pickList.AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m);
        pickList.AddLine(Guid.NewGuid(), Guid.NewGuid(), 3m);

        pickList.ConfirmPick(first.Id, 5m, null, null, null, null, null);

        // An untouched line must not be mistaken for a deliberate zero pick.
        Assert.Throws<InvalidOperationException>(() => pickList.Complete(Now));
    }

    [Fact]
    public void Complete_WithEveryLineResolved_Succeeds()
    {
        var pickList = CreatePickList();
        var first = pickList.AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m);
        var second = pickList.AddLine(Guid.NewGuid(), Guid.NewGuid(), 3m);

        pickList.ConfirmPick(first.Id, 5m, null, null, null, null, null);
        pickList.MarkLineUnavailable(second.Id, "Shelf empty.");

        pickList.Complete(Now);

        Assert.Equal(PickListStatus.Completed, pickList.Status);
        Assert.Equal(5m, pickList.TotalPickedQuantity);
    }

    [Fact]
    public void ConfirmPick_AfterCompletion_Throws()
    {
        var (pickList, lineId) = WithLine();
        pickList.ConfirmPick(lineId, 10m, SuggestedLotId, "LOT-A", null, null, null);
        pickList.Complete(Now);

        Assert.Throws<InvalidOperationException>(() =>
            pickList.ConfirmPick(lineId, 5m, SuggestedLotId, "LOT-A", null, null, null));
    }

    [Fact]
    public void Cancel_ACompletedPickList_Throws()
    {
        var (pickList, lineId) = WithLine();
        pickList.ConfirmPick(lineId, 10m, SuggestedLotId, "LOT-A", null, null, null);
        pickList.Complete(Now);

        Assert.Throws<InvalidOperationException>(() => pickList.Cancel());
    }
}
