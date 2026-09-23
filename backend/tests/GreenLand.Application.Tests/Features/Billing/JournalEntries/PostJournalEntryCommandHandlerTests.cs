using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

public class PostJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _fiscalPeriodId;
    private Guid _approvedEntryId;

    public PostJournalEntryCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(accountA, accountB);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;

        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Test entry");
        entry.AddLine(JournalEntryLine.Create(accountA.Id, 100m, 0m, "USD", 1m, 100m, 0m));
        entry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 100m, "USD", 1m, 0m, 100m));
        entry.SubmitForApproval();
        entry.Approve();

        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();

        _approvedEntryId = entry.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PostJournalEntryCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), _currentUser);

    [Fact]
    public async Task Handle_ApprovedEntry_PostsSuccessfully()
    {
        var result = await CreateHandler().Handle(new PostJournalEntryCommand(_approvedEntryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == _approvedEntryId);
        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.NotNull(entry.PostedAt);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostJournalEntryCommand(_approvedEntryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
