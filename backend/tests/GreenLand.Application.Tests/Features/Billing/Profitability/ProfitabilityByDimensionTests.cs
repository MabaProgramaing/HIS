using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Profitability;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Profitability;

/// <summary>Spec §76: profitability by a ledger dimension comes from the posted lines, withholds the sensitive
/// figures from callers without their grants (spec §61), and pools postings that carry no dimension value.</summary>
public class ProfitabilityByDimensionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };

    private readonly Guid _periodId;
    private readonly Guid _hebron;
    private readonly Guid _ramallah;

    public ProfitabilityByDimensionTests()
    {
        var db = _fixture.DbContext;
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var march = FiscalPeriod.Create(year.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        var cash = Account.Create("1000", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var stock = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales", AccountType.Revenue, isPostingAccount: true);
        var cogs = Account.Create("5000", "Cost of goods sold", AccountType.Expense, isPostingAccount: true);
        var rent = Account.Create("6100", "Rent", AccountType.Expense, isPostingAccount: true);
        var hebron = Branch.Create("HEB", "Hebron");
        var ramallah = Branch.Create("RAM", "Ramallah");

        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(march);
        db.Accounts.AddRange(cash, stock, revenue, cogs, rent);
        db.Branches.AddRange(hebron, ramallah);
        db.InventoryPostingAccountMaps.Add(InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, cogs.Id));

        _periodId = march.Id;
        _hebron = hebron.Id;
        _ramallah = ramallah.Id;

        // Hebron: a 1000 cash sale costing 600, and 150 rent. Ramallah's 400 sale carries no branch at all.
        db.JournalEntries.Add(Posted(new DateOnly(2026, 3, 15), (cash.Id, 1000m, 0m, _hebron), (revenue.Id, 0m, 1000m, _hebron)));
        db.JournalEntries.Add(Posted(new DateOnly(2026, 3, 15), (cogs.Id, 600m, 0m, _hebron), (stock.Id, 0m, 600m, _hebron)));
        db.JournalEntries.Add(Posted(new DateOnly(2026, 3, 15), (rent.Id, 150m, 0m, _hebron), (cash.Id, 0m, 150m, _hebron)));
        db.JournalEntries.Add(Posted(new DateOnly(2026, 3, 20), (cash.Id, 400m, 0m, null), (revenue.Id, 0m, 400m, null)));
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private JournalEntry Posted(DateOnly date, params (Guid Account, decimal Debit, decimal Credit, Guid? Branch)[] lines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, date, "Test", null, null);

        foreach (var (account, debit, credit, branch) in lines)
            entry.AddLine(JournalEntryLine.Create(account, debit, credit, "USD", 1m, debit, credit, branchId: branch));

        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(new DateTimeOffset(2026, 3, 31, 12, 0, 0, TimeSpan.Zero));
        return entry;
    }

    private Task<Result<IReadOnlyList<ProfitabilityLineDto>>> RunAsync(ProfitabilityDimension dimension, DateOnly from, DateOnly to) =>
        new GetProfitabilityByDimensionQueryHandler(_fixture.DbContext, _user)
            .Handle(new GetProfitabilityByDimensionQuery(dimension, from, to), CancellationToken.None);

    private static readonly DateOnly FromDate = new(2026, 1, 1);
    private static readonly DateOnly ToDate = new(2026, 3, 31);

    [Fact]
    public async Task Branch_CutsEachDimensionValue_AndPoolsUntaggedPostings()
    {
        _user.GrantedPermissions = [SensitiveFinancialPermissions.ViewCost, SensitiveFinancialPermissions.ViewMargin, SensitiveFinancialPermissions.ViewNetProfit];

        var rows = (await RunAsync(ProfitabilityDimension.Branch, FromDate, ToDate)).Value;

        var hebron = rows.Single(r => r.Id == _hebron);
        Assert.Equal("HEB", hebron.Code);
        Assert.Equal("Hebron", hebron.Name);
        Assert.Equal(1000m, hebron.Revenue);
        Assert.Equal(600m, hebron.CostOfSales);
        Assert.Equal(400m, hebron.GrossProfit);
        Assert.Equal(40m, hebron.GrossMarginPercent);
        Assert.Equal(150m, hebron.OtherExpenses);
        Assert.Equal(250m, hebron.NetProfit);

        var untagged = rows.Single(r => r.Id is null);
        Assert.Null(untagged.Code);
        Assert.Equal(400m, untagged.Revenue);
        Assert.Equal(400m, untagged.NetProfit);

        Assert.DoesNotContain(rows, r => r.Id == _ramallah);
        Assert.Equal(1000m, rows[0].Revenue);
    }

    [Fact]
    public async Task SensitiveFigures_AreWithheldWithoutTheirGrants()
    {
        _user.GrantedPermissions = [];

        var hebron = (await RunAsync(ProfitabilityDimension.Branch, FromDate, ToDate)).Value.Single(r => r.Id == _hebron);

        Assert.Equal(1000m, hebron.Revenue);
        Assert.Equal(150m, hebron.OtherExpenses);
        Assert.Null(hebron.CostOfSales);
        Assert.Null(hebron.GrossProfit);
        Assert.Null(hebron.GrossMarginPercent);
        Assert.Null(hebron.NetProfit);
    }

    [Fact]
    public async Task MarginGrantAlone_RevealsGrossProfit_NotNetProfit()
    {
        _user.GrantedPermissions = [SensitiveFinancialPermissions.ViewMargin];

        var hebron = (await RunAsync(ProfitabilityDimension.Branch, FromDate, ToDate)).Value.Single(r => r.Id == _hebron);

        Assert.Equal(400m, hebron.GrossProfit);
        Assert.Null(hebron.NetProfit);
        Assert.Null(hebron.CostOfSales);
    }

    [Fact]
    public async Task PostingsOutsideTheRange_AreExcluded()
    {
        _user.GrantedPermissions = [SensitiveFinancialPermissions.ViewCost, SensitiveFinancialPermissions.ViewMargin, SensitiveFinancialPermissions.ViewNetProfit];

        var rows = (await RunAsync(ProfitabilityDimension.Branch, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30))).Value;

        Assert.Empty(rows);
    }

    [Fact]
    public async Task InvertedRange_IsRejected()
    {
        var result = await RunAsync(ProfitabilityDimension.Branch, ToDate, FromDate);

        Assert.True(result.IsFailure);
        Assert.Equal("Profitability.InvalidRange", result.FirstError.Code);
    }
}
