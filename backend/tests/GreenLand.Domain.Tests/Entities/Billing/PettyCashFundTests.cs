using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PettyCashFundTests
{
    private static PettyCashFund CreateFund() =>
        PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", Guid.NewGuid(), 500m);

    [Fact]
    public void Create_ValidFund_SetsAllFieldsAndStartsActive()
    {
        var fundAccountId = Guid.NewGuid();
        var fund = PettyCashFund.Create("pcf1", " Front Desk Fund ", " Jane Doe ", fundAccountId, 500m);

        Assert.Equal("PCF1", fund.Code);
        Assert.Equal("Front Desk Fund", fund.Name);
        Assert.Equal("Jane Doe", fund.CustodianName);
        Assert.Equal(fundAccountId, fund.FundAccountId);
        Assert.Equal(500m, fund.ImprestAmount);
        Assert.True(fund.IsActive);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashFund.Create("", "Front Desk Fund", "Jane Doe", Guid.NewGuid(), 500m));

    [Fact]
    public void Create_EmptyFundAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", Guid.Empty, 500m));

    [Fact]
    public void Create_NegativeImprestAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", Guid.NewGuid(), -1m));

    [Fact]
    public void Deactivate_ActiveFund_SetsIsActiveFalse()
    {
        var fund = CreateFund();

        fund.Deactivate();

        Assert.False(fund.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedFund_SetsIsActiveTrue()
    {
        var fund = CreateFund();
        fund.Deactivate();

        fund.Reactivate();

        Assert.True(fund.IsActive);
    }
}
