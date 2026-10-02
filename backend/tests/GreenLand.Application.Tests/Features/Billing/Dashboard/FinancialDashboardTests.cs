using GreenLand.Application.Features.Billing.Dashboard;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Billing.Dashboard;

/// <summary>Spec §74-77, §201: the dashboard's figures come straight from the posted ledger and open invoices,
/// and sensitive ones are withheld from callers without the grant (spec §61).</summary>
public class FinancialDashboardTests : IDisposable
{
    private static readonly DateOnly AsOf = new(2026, 3, 31);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 31, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };

    public FinancialDashboardTests()
    {
        var db = _fixture.DbContext;
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var march = FiscalPeriod.Create(year.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        var cash = Account.Create("1000", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var stock = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales", AccountType.Revenue, isPostingAccount: true);
        var cogs = Account.Create("5000", "Cost of goods sold", AccountType.Expense, isPostingAccount: true);
        var rent = Account.Create("6100", "Rent", AccountType.Expense, isPostingAccount: true);

        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(march);
        db.Accounts.AddRange(cash, stock, revenue, cogs, rent);
        db.InventoryPostingAccountMaps.Add(InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, cogs.Id));

        // Cash sale of 1000 costing 600, and 150 rent paid.
        db.JournalEntries.Add(Posted(march.Id, (cash.Id, 1000m, 0m), (revenue.Id, 0m, 1000m)));
        db.JournalEntries.Add(Posted(march.Id, (cogs.Id, 600m, 0m), (stock.Id, 0m, 600m)));
        db.JournalEntries.Add(Posted(march.Id, (rent.Id, 150m, 0m), (cash.Id, 0m, 150m)));
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private JournalEntry Posted(Guid periodId, params (Guid Account, decimal Debit, decimal Credit)[] lines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", periodId, new DateOnly(2026, 3, 15), "Test", null, null);

        foreach (var (account, debit, credit) in lines)
            entry.AddLine(JournalEntryLine.Create(account, debit, credit, "USD", 1m, debit, credit));

        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(_clock.UtcNow);
        return entry;
    }

    private Task<FinancialDashboardDto> DashboardAsync() =>
        new GetFinancialDashboardQueryHandler(_fixture.DbContext, _clock, _user)
            .Handle(new GetFinancialDashboardQuery(AsOf), CancellationToken.None)
            .ContinueWith(t => t.Result.Value);

    [Fact]
    public async Task Kpis_ComeFromThePostedLedger()
    {
        var d = await DashboardAsync();

        Assert.Equal(new DateOnly(2026, 1, 1), d.From);
        Assert.Equal(1000m, d.Kpis.Revenue);
        Assert.Equal(750m, d.Kpis.Expenses);
        Assert.Equal(600m, d.Kpis.CostOfSales);
        Assert.Equal(400m, d.Kpis.GrossProfit);
        Assert.Equal(250m, d.Kpis.NetProfit);
        Assert.Equal(850m, d.Kpis.Cash);
        Assert.Equal(40m, d.Health.GrossMarginPercent);
        Assert.Equal(25m, d.Health.NetMarginPercent);

        var march = d.Trend.Single(p => p.Month == new DateOnly(2026, 3, 1));
        Assert.Equal(1000m, march.Revenue);
        Assert.Equal(850m, march.NetCashFlow);
        Assert.Equal(12, d.Trend.Count);
    }

    [Fact]
    public async Task SensitiveFigures_AreWithheldWithoutTheirGrants()
    {
        _user.GrantedPermissions = ["billing:dashboard:read"];

        var d = await DashboardAsync();

        Assert.Equal(1000m, d.Kpis.Revenue);
        Assert.Null(d.Kpis.CostOfSales);
        Assert.Null(d.Kpis.GrossProfit);
        Assert.Null(d.Kpis.NetProfit);
        Assert.Null(d.Kpis.Cash);
        Assert.Null(d.Health.CurrentRatio);
        Assert.Null(d.Health.GrossMarginPercent);
        Assert.All(d.Trend, p => Assert.Null(p.NetProfit));
        Assert.False(d.Visibility.Margin);
    }

    [Fact]
    public async Task MarginGrant_AloneRevealsOnlyGrossProfit()
    {
        _user.GrantedPermissions = ["billing:dashboard:read", SensitiveFinancialPermissions.ViewMargin];

        var d = await DashboardAsync();

        Assert.Equal(400m, d.Kpis.GrossProfit);
        Assert.Null(d.Kpis.NetProfit);
    }
}
