using GreenLand.Application.Features.Billing.Cheques.Commands.BounceCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.CancelCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.ClearCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.DepositIncomingCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.RecordIncomingCheque;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Cheques;

/// <summary>Walks both cheque directions' full lifecycles through the real command handlers,
/// checking the derived GL impact (or deliberate absence of one) at each step -- the same "prove it
/// for real" bar this session's other posting-timing-sensitive slices (Petty Cash, Bank
/// Reconciliation) set.</summary>
public class ChequeLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _bankAccountId;
    private readonly Guid _cashGlAccountId;
    private readonly Guid _payableId;
    private readonly Guid _receivableId;

    public ChequeLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, payable, receivable);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _bankAccountId = bankAccount.Id;
        _cashGlAccountId = cash.Id;
        _payableId = payable.Id;
        _receivableId = receivable.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private IssueOutgoingChequeCommandHandler IssueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordIncomingChequeCommandHandler RecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private DepositIncomingChequeCommandHandler DepositHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ClearChequeCommandHandler ClearHandler() => new(_fixture.UnitOfWork);
    private BounceChequeCommandHandler BounceHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private CancelChequeCommandHandler CancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task OutgoingCheque_IssueThenClear_PostsOnceAndNeverAgain()
    {
        var issueResult = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1001", _bankAccountId, "Acme Supplies", 250m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        Assert.True(issueResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var cheque = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == issueResult.Value);
        Assert.Equal(ChequeStatus.Recorded, cheque.Status);
        Assert.NotNull(cheque.JournalEntryId);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == cheque.JournalEntryId);
        Assert.Equal(250m, entry.Lines.Single(l => l.AccountId == _payableId).DebitAmount);
        Assert.Equal(250m, entry.Lines.Single(l => l.AccountId == _cashGlAccountId).CreditAmount);
        _fixture.DbContext.ChangeTracker.Clear();

        var clearResult = await ClearHandler().Handle(new ClearChequeCommand(cheque.Id), CancellationToken.None);
        Assert.True(clearResult.IsSuccess);
        Assert.Equal(1, await _fixture.DbContext.JournalEntries.CountAsync());

        var cleared = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == cheque.Id);
        Assert.Equal(ChequeStatus.Cleared, cleared.Status);
    }

    [Fact]
    public async Task OutgoingCheque_Bounce_ReversesTheOriginalEntry()
    {
        var issueResult = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1002", _bankAccountId, "Acme Supplies", 300m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var bounceResult = await BounceHandler().Handle(
            new BounceChequeCommand(issueResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 15), null), CancellationToken.None);

        Assert.True(bounceResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var cheque = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == issueResult.Value);
        Assert.Equal(ChequeStatus.Bounced, cheque.Status);
        Assert.Equal(bounceResult.Value, cheque.ReversalJournalEntryId);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == bounceResult.Value);
        Assert.Equal(300m, reversal.Lines.Single(l => l.AccountId == _payableId).CreditAmount);

        var original = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == cheque.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Reversed, original.Status);
    }

    [Fact]
    public async Task OutgoingCheque_Cancel_ReversesTheOriginalEntry()
    {
        var issueResult = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1003", _bankAccountId, "Acme Supplies", 100m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelResult = await CancelHandler().Handle(
            new CancelChequeCommand(issueResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 12), null), CancellationToken.None);

        Assert.True(cancelResult.IsSuccess);
        Assert.NotNull(cancelResult.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        var cheque = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == issueResult.Value);
        Assert.Equal(ChequeStatus.Cancelled, cheque.Status);
        Assert.Equal(2, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task IncomingCheque_RecordThenDepositThenClear_PostsOnlyAtDeposit()
    {
        var recordResult = await RecordHandler().Handle(
            new RecordIncomingChequeCommand("2001", _bankAccountId, "Acme Customer", 500m, new DateOnly(2026, 1, 5), null, _receivableId, null),
            CancellationToken.None);
        Assert.True(recordResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var recorded = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == recordResult.Value);
        Assert.Equal(ChequeStatus.Recorded, recorded.Status);
        Assert.Null(recorded.JournalEntryId);
        Assert.Equal(0, await _fixture.DbContext.JournalEntries.CountAsync());
        _fixture.DbContext.ChangeTracker.Clear();

        var depositResult = await DepositHandler().Handle(
            new DepositIncomingChequeCommand(recordResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 8)), CancellationToken.None);
        Assert.True(depositResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var deposited = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == recordResult.Value);
        Assert.Equal(ChequeStatus.Deposited, deposited.Status);

        var depositEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == deposited.JournalEntryId);
        Assert.Equal(500m, depositEntry.Lines.Single(l => l.AccountId == _receivableId).CreditAmount);
        _fixture.DbContext.ChangeTracker.Clear();

        var clearResult = await ClearHandler().Handle(new ClearChequeCommand(recordResult.Value), CancellationToken.None);
        Assert.True(clearResult.IsSuccess);
        Assert.Equal(1, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task IncomingCheque_CancelBeforeDeposit_NeverPostsAnything()
    {
        var recordResult = await RecordHandler().Handle(
            new RecordIncomingChequeCommand("2002", _bankAccountId, "Acme Customer", 200m, new DateOnly(2026, 1, 5), null, _receivableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelResult = await CancelHandler().Handle(
            new CancelChequeCommand(recordResult.Value, null, null, null), CancellationToken.None);

        Assert.True(cancelResult.IsSuccess);
        Assert.Null(cancelResult.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        var cheque = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == recordResult.Value);
        Assert.Equal(ChequeStatus.Cancelled, cheque.Status);
        Assert.Equal(0, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task IncomingCheque_BounceAfterDeposit_ReversesTheDepositEntry()
    {
        var recordResult = await RecordHandler().Handle(
            new RecordIncomingChequeCommand("2003", _bankAccountId, "Acme Customer", 400m, new DateOnly(2026, 1, 5), null, _receivableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await DepositHandler().Handle(new DepositIncomingChequeCommand(recordResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 8)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var bounceResult = await BounceHandler().Handle(
            new BounceChequeCommand(recordResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 12), null), CancellationToken.None);

        Assert.True(bounceResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        var cheque = await _fixture.DbContext.Cheques.FirstAsync(c => c.Id == recordResult.Value);
        Assert.Equal(ChequeStatus.Bounced, cheque.Status);
        Assert.Equal(2, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task CancelCheque_PostedChequeWithoutReversalDetails_Fails()
    {
        var issueResult = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1004", _bankAccountId, "Acme Supplies", 100m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CancelHandler().Handle(new CancelChequeCommand(issueResult.Value, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Cheque.MissingReversalDetails", result.FirstError.Code);
    }

    [Fact]
    public async Task BounceCheque_NeverPostedIncomingCheque_Fails()
    {
        var recordResult = await RecordHandler().Handle(
            new RecordIncomingChequeCommand("2004", _bankAccountId, "Acme Customer", 100m, new DateOnly(2026, 1, 5), null, _receivableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await BounceHandler().Handle(new BounceChequeCommand(recordResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 8), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Cheque.NotPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task DepositIncomingCheque_OnOutgoingCheque_Fails()
    {
        var issueResult = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1005", _bankAccountId, "Acme Supplies", 100m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DepositHandler().Handle(new DepositIncomingChequeCommand(issueResult.Value, _fiscalPeriodId, new DateOnly(2026, 1, 12)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Cheque.NotIncoming", result.FirstError.Code);
    }

    [Fact]
    public async Task IssueOutgoingCheque_DuplicateChequeNumberOnSameBankAccount_Fails()
    {
        await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1006", _bankAccountId, "Acme Supplies", 100m, new DateOnly(2026, 1, 10), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await IssueHandler().Handle(
            new IssueOutgoingChequeCommand("1006", _bankAccountId, "Other Payee", 50m, new DateOnly(2026, 1, 11), null, _fiscalPeriodId, _payableId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Cheque.ChequeNumberTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
