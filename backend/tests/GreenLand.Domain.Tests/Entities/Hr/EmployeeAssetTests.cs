using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class EmployeeAssetTests
{
    private static readonly DateOnly IssueDate = new(2026, 1, 10);
    private static readonly DateOnly ReturnDate = new(2026, 6, 10);

    [Fact]
    public void Create_Valid_StartsIssued()
    {
        var asset = CreateValidAsset();

        Assert.Equal(EmployeeAssetStatus.Issued, asset.Status);
    }

    [Fact]
    public void Create_WithEmptyEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            EmployeeAsset.Create(Guid.Empty, AssetType.Laptop, IssueDate, AssetCondition.New));
    }

    [Fact]
    public void Create_WithReturnDueDateBeforeIssueDate_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            EmployeeAsset.Create(Guid.NewGuid(), AssetType.Laptop, IssueDate, AssetCondition.New, returnDueDate: IssueDate.AddDays(-1)));
    }

    [Fact]
    public void RecordReturn_WhenIssued_MovesToReturned()
    {
        var asset = CreateValidAsset();

        asset.RecordReturn(ReturnDate, AssetCondition.Good, "Minor scratches");

        Assert.Equal(EmployeeAssetStatus.Returned, asset.Status);
        Assert.Equal(ReturnDate, asset.ReturnDate);
        Assert.Equal(AssetCondition.Good, asset.ReturnCondition);
    }

    [Fact]
    public void RecordReturn_WhenAlreadyReturned_Throws()
    {
        var asset = CreateValidAsset();
        asset.RecordReturn(ReturnDate, AssetCondition.Good, null);

        Assert.Throws<InvalidOperationException>(() => asset.RecordReturn(ReturnDate.AddDays(1), AssetCondition.Good, null));
    }

    [Fact]
    public void RecordReturn_BeforeIssueDate_Throws()
    {
        var asset = CreateValidAsset();

        Assert.Throws<ArgumentException>(() => asset.RecordReturn(IssueDate.AddDays(-1), AssetCondition.Good, null));
    }

    private static EmployeeAsset CreateValidAsset() =>
        EmployeeAsset.Create(Guid.NewGuid(), AssetType.Laptop, IssueDate, AssetCondition.New, "Dell Latitude", "SN-12345");
}
