using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class ChequeTests
{
    private static Cheque CreateOutgoing() =>
        Cheque.CreateOutgoing(id => $"CHQ-{id:N}"[..8], "1001", Guid.NewGuid(), "Acme Supplies", 250m, new DateOnly(2026, 1, 10), null, Guid.NewGuid(), Guid.NewGuid());

    private static Cheque CreateIncoming() =>
        Cheque.CreateIncoming(id => $"CHQ-{id:N}"[..8], "2001", Guid.NewGuid(), "Acme Customer", 500m, new DateOnly(2026, 1, 10), null, Guid.NewGuid());

    [Fact]
    public void CreateOutgoing_ValidCheque_StartsRecordedAndAlreadyPosted()
    {
        var journalEntryId = Guid.NewGuid();
        var cheque = Cheque.CreateOutgoing(id => $"CHQ-{id:N}"[..8], "1001", Guid.NewGuid(), "Acme Supplies", 250m, new DateOnly(2026, 1, 10), null, Guid.NewGuid(), journalEntryId);

        Assert.Equal(ChequeDirection.Outgoing, cheque.Direction);
        Assert.Equal(ChequeStatus.Recorded, cheque.Status);
        Assert.Equal(journalEntryId, cheque.JournalEntryId);
        Assert.Null(cheque.ReversalJournalEntryId);
    }

    [Fact]
    public void CreateOutgoing_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Cheque.CreateOutgoing(id => $"CHQ-{id:N}"[..8], "1001", Guid.NewGuid(), "Acme Supplies", 250m, new DateOnly(2026, 1, 10), null, Guid.NewGuid(), Guid.Empty));

    [Fact]
    public void CreateIncoming_ValidCheque_StartsRecordedAndUnposted()
    {
        var cheque = CreateIncoming();

        Assert.Equal(ChequeDirection.Incoming, cheque.Direction);
        Assert.Equal(ChequeStatus.Recorded, cheque.Status);
        Assert.Null(cheque.JournalEntryId);
    }

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Cheque.CreateIncoming(id => $"CHQ-{id:N}"[..8], "2001", Guid.NewGuid(), "Acme Customer", 0m, new DateOnly(2026, 1, 10), null, Guid.NewGuid()));

    [Fact]
    public void Create_DueDateBeforeIssueDate_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Cheque.CreateIncoming(id => $"CHQ-{id:N}"[..8], "2001", Guid.NewGuid(), "Acme Customer", 500m, new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 5), Guid.NewGuid()));

    [Fact]
    public void Deposit_IncomingChequeRecorded_SetsJournalEntryAndTransitionsToDeposited()
    {
        var cheque = CreateIncoming();
        var journalEntryId = Guid.NewGuid();

        cheque.Deposit(journalEntryId);

        Assert.Equal(ChequeStatus.Deposited, cheque.Status);
        Assert.Equal(journalEntryId, cheque.JournalEntryId);
    }

    [Fact]
    public void Deposit_OutgoingCheque_Throws()
    {
        var cheque = CreateOutgoing();

        Assert.Throws<InvalidOperationException>(() => cheque.Deposit(Guid.NewGuid()));
    }

    [Fact]
    public void Deposit_AlreadyDepositedCheque_Throws()
    {
        var cheque = CreateIncoming();
        cheque.Deposit(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => cheque.Deposit(Guid.NewGuid()));
    }

    [Fact]
    public void Clear_UnpostedIncomingCheque_Throws()
    {
        var cheque = CreateIncoming();

        Assert.Throws<InvalidOperationException>(() => cheque.Clear());
    }

    [Fact]
    public void Clear_PostedOutgoingCheque_TransitionsToCleared()
    {
        var cheque = CreateOutgoing();

        cheque.Clear();

        Assert.Equal(ChequeStatus.Cleared, cheque.Status);
    }

    [Fact]
    public void Clear_DepositedIncomingCheque_TransitionsToCleared()
    {
        var cheque = CreateIncoming();
        cheque.Deposit(Guid.NewGuid());

        cheque.Clear();

        Assert.Equal(ChequeStatus.Cleared, cheque.Status);
    }

    [Fact]
    public void Clear_AlreadyClearedCheque_Throws()
    {
        var cheque = CreateOutgoing();
        cheque.Clear();

        Assert.Throws<InvalidOperationException>(() => cheque.Clear());
    }

    [Fact]
    public void Bounce_PostedOutgoingCheque_SetsReversalAndStatus()
    {
        var cheque = CreateOutgoing();
        var reversalId = Guid.NewGuid();

        cheque.Bounce(reversalId);

        Assert.Equal(ChequeStatus.Bounced, cheque.Status);
        Assert.Equal(reversalId, cheque.ReversalJournalEntryId);
    }

    [Fact]
    public void Bounce_UnpostedIncomingCheque_Throws()
    {
        var cheque = CreateIncoming();

        Assert.Throws<InvalidOperationException>(() => cheque.Bounce(Guid.NewGuid()));
    }

    [Fact]
    public void Bounce_AlreadyClearedCheque_Throws()
    {
        var cheque = CreateOutgoing();
        cheque.Clear();

        Assert.Throws<InvalidOperationException>(() => cheque.Bounce(Guid.NewGuid()));
    }

    [Fact]
    public void Cancel_PostedOutgoingChequeWithoutReversal_Throws()
    {
        var cheque = CreateOutgoing();

        Assert.Throws<ArgumentException>(() => cheque.Cancel(null));
    }

    [Fact]
    public void Cancel_PostedOutgoingChequeWithReversal_TransitionsToCancelled()
    {
        var cheque = CreateOutgoing();
        var reversalId = Guid.NewGuid();

        cheque.Cancel(reversalId);

        Assert.Equal(ChequeStatus.Cancelled, cheque.Status);
        Assert.Equal(reversalId, cheque.ReversalJournalEntryId);
    }

    [Fact]
    public void Cancel_UnpostedIncomingChequeWithReversal_Throws()
    {
        var cheque = CreateIncoming();

        Assert.Throws<ArgumentException>(() => cheque.Cancel(Guid.NewGuid()));
    }

    [Fact]
    public void Cancel_UnpostedIncomingChequeWithoutReversal_TransitionsToCancelled()
    {
        var cheque = CreateIncoming();

        cheque.Cancel(null);

        Assert.Equal(ChequeStatus.Cancelled, cheque.Status);
        Assert.Null(cheque.ReversalJournalEntryId);
    }

    [Fact]
    public void Cancel_DepositedIncomingCheque_Throws()
    {
        var cheque = CreateIncoming();
        cheque.Deposit(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => cheque.Cancel(Guid.NewGuid()));
    }
}
