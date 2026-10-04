using GreenLand.Application.Features.Billing.Reports.Queries.GetAccountActivity;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

/// <summary>Spec §75/§151 drill-down: account -> journal entry -> the document that posted it.</summary>
public class GetAccountActivityQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _cashId;
    private readonly Guid _revenueId;
    private readonly Guid _companyId;
    private readonly Guid _branchId;

    public GetAccountActivityQueryHandlerTests()
    {
        var db = _fixture.DbContext;
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var company = Company.Create("MAIN", "Main Co");
        var branch = Branch.Create("HEB", "Hebron");

        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(cash, revenue);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        (_periodId, _cashId, _revenueId, _companyId, _branchId) = (period.Id, cash.Id, revenue.Id, company.Id, branch.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private GetAccountActivityQueryHandler CreateHandler() => new(_fixture.DbContext);

    private void PostEntry(DateOnly date, decimal amount, string? sourceType, Guid? sourceId, Guid? companyId = null, Guid? branchId = null)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, date, "Test", sourceType, sourceId);
        entry.AddLine(JournalEntryLine.Create(_cashId, amount, 0m, "USD", 1m, amount, 0m, companyId: companyId, branchId: branchId));
        entry.AddLine(JournalEntryLine.Create(_revenueId, 0m, amount, "USD", 1m, 0m, amount, companyId: companyId, branchId: branchId));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsLinesInRange_WithTheirSourceDocument()
    {
        var invoiceId = Guid.NewGuid();
        PostEntry(new DateOnly(2026, 1, 10), 500m, "SalesInvoice", invoiceId);
        PostEntry(new DateOnly(2026, 1, 20), 300m, null, null); // hand-keyed, no source
        PostEntry(new DateOnly(2026, 2, 1), 999m, "SalesInvoice", Guid.NewGuid()); // outside the range

        var result = await CreateHandler().Handle(
            new GetAccountActivityQuery(_revenueId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);
        Assert.Equal(800m, result.Value.TotalCredit);

        var withSource = result.Value.Lines.Single(l => l.SourceType == "SalesInvoice");
        Assert.Equal(invoiceId, withSource.SourceId);
        Assert.Equal(500m, withSource.Credit);

        var handKeyed = result.Value.Lines.Single(l => l.SourceType == null);
        Assert.Null(handKeyed.SourceId);
    }

    [Fact]
    public async Task Handle_FilteredByCompanyOrBranch_OnlyReturnsMatchingLines()
    {
        PostEntry(new DateOnly(2026, 1, 5), 100m, null, null, companyId: _companyId, branchId: _branchId);
        PostEntry(new DateOnly(2026, 1, 6), 200m, null, null); // no company/branch

        var byCompany = await CreateHandler().Handle(
            new GetAccountActivityQuery(_revenueId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), CompanyId: _companyId), CancellationToken.None);
        Assert.Equal(100m, Assert.Single(byCompany.Value.Lines).Credit);

        var byBranch = await CreateHandler().Handle(
            new GetAccountActivityQuery(_revenueId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), BranchId: _branchId), CancellationToken.None);
        Assert.Equal(100m, Assert.Single(byBranch.Value.Lines).Credit);

        var unfiltered = await CreateHandler().Handle(
            new GetAccountActivityQuery(_revenueId, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.Equal(2, unfiltered.Value.Lines.Count);
    }

    [Fact]
    public async Task Handle_NonExistentAccount_Fails()
    {
        var result = await CreateHandler().Handle(
            new GetAccountActivityQuery(Guid.NewGuid(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AccountActivity.AccountNotFound", result.FirstError.Code);
    }
}
