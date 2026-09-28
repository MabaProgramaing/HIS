using GreenLand.Application.Features.Billing.Dashboard;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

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
        // Every sensitive-figure grant except inventory:analytics:read -- that one is deliberately left out
        // here since GetInventoryKpisQueryHandler's own query does not translate under this class's
        // lightweight SQLite fixture (see InventoryKpis_NullWithoutThePermission's own note); granting it
        // would exercise that path and fail this test for a reason unrelated to what it actually checks.
        _user.GrantedPermissions = [
            "billing:dashboard:read", SensitiveFinancialPermissions.ViewCost, SensitiveFinancialPermissions.ViewMargin,
            SensitiveFinancialPermissions.ViewNetProfit, SensitiveFinancialPermissions.ViewBankBalance,
        ];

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

    [Fact]
    public async Task RevenueByBranchAndDepartment_ReflectsTaggedLines_AndPoolsUntaggedSeparately()
    {
        // Excludes inventory:analytics:read -- see Kpis_ComeFromThePostedLedger's own note.
        _user.GrantedPermissions = ["billing:dashboard:read"];

        var db = _fixture.DbContext;
        var branch = Branch.Create("HEB", "Hebron");
        var department = Department.Create("SALES", "Sales");
        db.Branches.Add(branch);
        db.Departments.Add(department);

        var revenue = await db.Accounts.SingleAsync(a => a.Code == "4000");
        var cash = await db.Accounts.SingleAsync(a => a.Code == "1000");

        var entry = JournalEntry.Create(id => $"JE-{id:N}", (await db.FiscalPeriods.SingleAsync()).Id, new DateOnly(2026, 3, 20), "Tagged sale", null, null);
        entry.AddLine(JournalEntryLine.Create(cash.Id, 200m, 0m, "USD", 1m, 200m, 0m));
        entry.AddLine(JournalEntryLine.Create(revenue.Id, 0m, 200m, "USD", 1m, 0m, 200m, branchId: branch.Id, departmentId: department.Id));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(_clock.UtcNow);
        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var d = await DashboardAsync();

        var branchCut = Assert.Single(d.RevenueByBranch, c => c.Id == branch.Id);
        Assert.Equal("HEB", branchCut.Code);
        Assert.Equal(200m, branchCut.Revenue);

        var untagged = Assert.Single(d.RevenueByBranch, c => c.Id == null);
        Assert.Equal(1000m, untagged.Revenue); // the original 1000 cash sale carries no branch

        var departmentCut = Assert.Single(d.RevenueByDepartment, c => c.Id == department.Id);
        Assert.Equal(200m, departmentCut.Revenue);
    }

    [Fact]
    public async Task TopProducts_AggregatesPostedSalesInvoiceLinesByItem()
    {
        // Excludes inventory:analytics:read -- see Kpis_ComeFromThePostedLedger's own note.
        _user.GrantedPermissions = ["billing:dashboard:read", "billing:sales-invoices:write"];

        var db = _fixture.DbContext;
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("WIDGET", "Widget", category.Id, uom.Id);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Items.Add(item);
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var period = await db.FiscalPeriods.SingleAsync();
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        db.Accounts.Add(receivable);
        await db.SaveChangesAsync();

        var revenue = await db.Accounts.SingleAsync(a => a.Code == "4000");

        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, db).Handle(
            new CreateSalesInvoiceCommand(customer.Id, period.Id, new DateOnly(2026, 3, 10), receivable.Id, revenue.Id, null, null,
                [new SalesInvoiceLineInput(item.Id, "Widgets", 2m, 50m, null, 0m, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        db.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(db, _fixture.UnitOfWork, _clock, _user).Handle(
            new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        db.ChangeTracker.Clear();

        var d = await DashboardAsync();

        var product = Assert.Single(d.TopProducts);
        Assert.Equal(item.Id, product.Id);
        Assert.Equal("WIDGET", product.Code);
        Assert.Equal(100m, product.Amount);
    }

    [Fact]
    public async Task InventoryKpis_NullWithoutThePermission()
    {
        _user.GrantedPermissions = ["billing:dashboard:read"];
        var withoutPermission = await DashboardAsync();
        Assert.Null(withoutPermission.InventoryKpis);
        // The positive case (granted -> present) is covered against real Postgres in
        // FinancialDashboardInventoryKpiTests -- GetInventoryKpisQueryHandler's own DateTimeOffset range
        // query does not translate under the lightweight SQLite fixture this class otherwise uses.
    }
}
