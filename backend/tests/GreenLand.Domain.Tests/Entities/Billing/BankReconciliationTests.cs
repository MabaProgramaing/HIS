using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BankReconciliationTests
{
    private static BankReconciliation CreateReconciliation() =>
        BankReconciliation.Create(Guid.NewGuid(), new DateOnly(2026, 1, 31), 5000m);

    [Fact]
    public void Create_ValidReconciliation_StartsInProgressWithNoLines()
    {
        var bankAccountId = Guid.NewGuid();
        var reconciliation = BankReconciliation.Create(bankAccountId, new DateOnly(2026, 1, 31), 5000m);

        Assert.Equal(bankAccountId, reconciliation.BankAccountId);
        Assert.Equal(new DateOnly(2026, 1, 31), reconciliation.StatementDate);
        Assert.Equal(5000m, reconciliation.StatementEndingBalance);
        Assert.Equal(BankReconciliationStatus.InProgress, reconciliation.Status);
        Assert.Empty(reconciliation.StatementLines);
    }

    [Fact]
    public void Create_EmptyBankAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => BankReconciliation.Create(Guid.Empty, new DateOnly(2026, 1, 31), 5000m));

    [Fact]
    public void AddStatementLine_ValidLine_AddsItToTheCollection()
    {
        var reconciliation = CreateReconciliation();

        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 500m, "REF1");

        Assert.Single(reconciliation.StatementLines);
        Assert.Equal(reconciliation.Id, line.BankReconciliationId);
        Assert.Equal(500m, line.Amount);
        Assert.Empty(line.Matches);
    }

    [Fact]
    public void AddStatementLine_NegativeAmount_AllowsIt()
    {
        var reconciliation = CreateReconciliation();

        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 16), "Fee", -25m, null);

        Assert.Equal(-25m, line.Amount);
    }

    [Fact]
    public void AddStatementLine_ZeroAmount_Throws()
    {
        var reconciliation = CreateReconciliation();

        Assert.Throws<ArgumentOutOfRangeException>(() => reconciliation.AddStatementLine(new DateOnly(2026, 1, 16), null, 0m, null));
    }

    [Fact]
    public void AddStatementLine_OnCompletedReconciliation_Throws()
    {
        var reconciliation = CreateReconciliation();
        reconciliation.Complete();

        Assert.Throws<InvalidOperationException>(() => reconciliation.AddStatementLine(new DateOnly(2026, 1, 16), null, 100m, null));
    }

    [Fact]
    public void MatchLine_ValidLine_AddsTheMatch()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);
        var transactionId = Guid.NewGuid();

        reconciliation.MatchLine(line.Id, [transactionId]);

        var match = Assert.Single(reconciliation.StatementLines.Single().Matches);
        Assert.Equal(transactionId, match.BankTransactionId);
        Assert.Equal(line.Id, match.BankStatementLineId);
    }

    [Fact]
    public void MatchLine_MultipleTransactions_AddsOneMatchPerTransaction()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);
        var transactionIdA = Guid.NewGuid();
        var transactionIdB = Guid.NewGuid();

        reconciliation.MatchLine(line.Id, [transactionIdA, transactionIdB]);

        var matches = reconciliation.StatementLines.Single().Matches;
        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, m => m.BankTransactionId == transactionIdA);
        Assert.Contains(matches, m => m.BankTransactionId == transactionIdB);
    }

    [Fact]
    public void MatchLine_AlreadyMatchedLine_Throws()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);
        reconciliation.MatchLine(line.Id, [Guid.NewGuid()]);

        Assert.Throws<InvalidOperationException>(() => reconciliation.MatchLine(line.Id, [Guid.NewGuid()]));
    }

    [Fact]
    public void MatchLine_NoTransactions_Throws()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);

        Assert.Throws<ArgumentException>(() => reconciliation.MatchLine(line.Id, []));
    }

    [Fact]
    public void MatchLine_UnknownLineId_Throws()
    {
        var reconciliation = CreateReconciliation();

        Assert.Throws<ArgumentException>(() => reconciliation.MatchLine(Guid.NewGuid(), [Guid.NewGuid()]));
    }

    [Fact]
    public void UnmatchLine_MatchedLine_ClearsAllMatches()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);
        reconciliation.MatchLine(line.Id, [Guid.NewGuid(), Guid.NewGuid()]);

        reconciliation.UnmatchLine(line.Id);

        Assert.Empty(reconciliation.StatementLines.Single().Matches);
    }

    [Fact]
    public void UnmatchLine_UnmatchedLine_Throws()
    {
        var reconciliation = CreateReconciliation();
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);

        Assert.Throws<InvalidOperationException>(() => reconciliation.UnmatchLine(line.Id));
    }

    [Fact]
    public void Complete_InProgressReconciliation_TransitionsToCompleted()
    {
        var reconciliation = CreateReconciliation();

        reconciliation.Complete();

        Assert.Equal(BankReconciliationStatus.Completed, reconciliation.Status);
    }

    [Fact]
    public void Complete_WithUnmatchedLinesStillOutstanding_Succeeds()
    {
        var reconciliation = CreateReconciliation();
        reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 500m, null);

        reconciliation.Complete();

        Assert.Equal(BankReconciliationStatus.Completed, reconciliation.Status);
    }

    [Fact]
    public void Complete_AlreadyCompletedReconciliation_Throws()
    {
        var reconciliation = CreateReconciliation();
        reconciliation.Complete();

        Assert.Throws<InvalidOperationException>(() => reconciliation.Complete());
    }
}
