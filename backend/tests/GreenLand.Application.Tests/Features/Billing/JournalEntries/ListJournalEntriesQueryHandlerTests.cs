using GreenLand.Application.Features.Billing.JournalEntries.Queries.ListJournalEntries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

/// <summary>Exercises the Sum() over a navigation collection inside the DTO projection
/// (e.Lines.Sum(...)) via real SQLite query translation, not just build-time compilation --
/// a correlated-subquery pattern EF Core supports, but worth confirming given a sibling handler
/// (ListSalesInvoicesQueryHandler) had a different EF-translation bug in the same layer.</summary>
public class ListJournalEntriesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListJournalEntriesQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ReturnsCorrectDebitCreditTotalsPerEntry()
    {
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var entry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Test entry");
        entry.AddLine(JournalEntryLine.Create(accountA.Id, 150m, 0m, "USD", 1m, 150m, 0m));
        entry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 150m, "USD", 1m, 0m, 150m));

        _fixture.DbContext.Accounts.AddRange(accountA, accountB);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListJournalEntriesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var summary = Assert.Single(result.Value);
        Assert.Equal(150m, summary.TotalDebit);
        Assert.Equal(150m, summary.TotalCredit);
    }

    [Fact]
    public async Task Handle_FilteredByBranchOrCompany_OnlyReturnsEntriesWithALineCarryingIt()
    {
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var branch = Branch.Create("HEB", "Hebron");
        var company = Company.Create("MAIN", "Main Co");

        var taggedEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Tagged");
        taggedEntry.AddLine(JournalEntryLine.Create(accountA.Id, 150m, 0m, "USD", 1m, 150m, 0m, branchId: branch.Id, companyId: company.Id));
        taggedEntry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 150m, "USD", 1m, 0m, 150m, branchId: branch.Id, companyId: company.Id));

        var untaggedEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 11), "Untagged");
        untaggedEntry.AddLine(JournalEntryLine.Create(accountA.Id, 200m, 0m, "USD", 1m, 200m, 0m));
        untaggedEntry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 200m, "USD", 1m, 0m, 200m));

        _fixture.DbContext.Accounts.AddRange(accountA, accountB);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Branches.Add(branch);
        _fixture.DbContext.Companies.Add(company);
        _fixture.DbContext.JournalEntries.AddRange(taggedEntry, untaggedEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var byBranch = await CreateHandler().Handle(new ListJournalEntriesQuery { BranchId = branch.Id }, CancellationToken.None);
        Assert.True(byBranch.IsSuccess);
        Assert.Equal(150m, Assert.Single(byBranch.Value).TotalDebit);

        var byCompany = await CreateHandler().Handle(new ListJournalEntriesQuery { CompanyId = company.Id }, CancellationToken.None);
        Assert.True(byCompany.IsSuccess);
        Assert.Equal(150m, Assert.Single(byCompany.Value).TotalDebit);

        var byOtherBranch = await CreateHandler().Handle(new ListJournalEntriesQuery { BranchId = Guid.NewGuid() }, CancellationToken.None);
        Assert.True(byOtherBranch.IsSuccess);
        Assert.Empty(byOtherBranch.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
