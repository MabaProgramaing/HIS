using GreenLand.Application.Features.Billing.JournalEntries.Commands.ReverseJournalEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

public class ReverseJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _postedEntryId;
    private readonly Guid _accountAId;
    private readonly Guid _accountBId;

    public ReverseJournalEntryCommandHandlerTests()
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
        _accountAId = accountA.Id;
        _accountBId = accountB.Id;

        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Original entry");
        entry.AddLine(JournalEntryLine.Create(accountA.Id, 100m, 0m, "USD", 1m, 100m, 0m));
        entry.AddLine(JournalEntryLine.Create(accountB.Id, 0m, 100m, "USD", 1m, 0m, 100m));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();

        _postedEntryId = entry.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private ReverseJournalEntryCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_PostedEntry_CreatesPostedReversalWithSwappedAmountsAndMarksOriginalReversed()
    {
        var command = new ReverseJournalEntryCommand(_postedEntryId, _fiscalPeriodId, new DateOnly(2026, 1, 15), "Correction");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var original = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == _postedEntryId);
        Assert.Equal(JournalEntryStatus.Reversed, original.Status);
        Assert.Equal(result.Value, original.ReversedByJournalEntryId);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
        Assert.Equal(_postedEntryId, reversal.ReversalOfJournalEntryId);

        var reversalDebitLine = reversal.Lines.Single(l => l.AccountId == _accountBId);
        var reversalCreditLine = reversal.Lines.Single(l => l.AccountId == _accountAId);
        Assert.Equal(100m, reversalDebitLine.DebitAmount);
        Assert.Equal(100m, reversalCreditLine.CreditAmount);
    }

    public void Dispose() => _fixture.Dispose();
}
