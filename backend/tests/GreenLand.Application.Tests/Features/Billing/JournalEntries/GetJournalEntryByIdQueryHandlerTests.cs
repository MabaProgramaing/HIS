using GreenLand.Application.Features.Billing.JournalEntries.Queries.GetJournalEntryById;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

public class GetJournalEntryByIdQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private GetJournalEntryByIdQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_EntryWithDimensions_ReturnsLinesWithAccountAndCostCenterCodes()
    {
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var costCenter = CostCenter.Create("CC1", "Operations", null);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Test entry");
        entry.AddLine(JournalEntryLine.Create(accountA.Id, 100m, 0m, "USD", 1m, 100m, 0m, costCenterId: costCenter.Id));
        entry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 100m, "USD", 1m, 0m, 100m));

        _fixture.DbContext.Accounts.AddRange(accountA, accountB);
        _fixture.DbContext.BillingCostCenters.Add(costCenter);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetJournalEntryByIdQuery(entry.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);

        var costCenterLine = result.Value.Lines.Single(l => l.AccountId == accountA.Id);
        Assert.Equal("1010", costCenterLine.AccountCode);
        Assert.Equal("CC1", costCenterLine.CostCenterCode);

        var otherLine = result.Value.Lines.Single(l => l.AccountId == accountB.Id);
        Assert.Null(otherLine.CostCenterCode);
    }

    [Fact]
    public async Task Handle_NonExistentEntry_ReturnsNotFound()
    {
        var result = await CreateHandler().Handle(new GetJournalEntryByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
