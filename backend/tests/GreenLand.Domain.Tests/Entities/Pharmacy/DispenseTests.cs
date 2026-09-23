using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class DispenseTests
{
    private static Dispense Create(Guid? checkedBy = null) =>
        Dispense.Create(
            "DISP-2026-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), checkedBy);

    [Fact]
    public void Create_StartsAsADraft()
    {
        Assert.Equal(DispenseStatus.Draft, Create().Status);
    }

    [Fact]
    public void Create_SelfCheck_Throws()
    {
        // An independent double check that the dispenser performs on themselves is not a check.
        var pharmacist = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Dispense.Create(
            "DISP-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), pharmacist, pharmacist));
    }

    [Fact]
    public void Create_WithoutLocation_Throws()
    {
        Assert.Throws<ArgumentException>(() => Dispense.Create(
            "DISP-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void CompleteStockCommit_WithoutBeginning_Throws()
    {
        // A dispense is never final without a reconciled stock movement.
        var dispense = Create();

        Assert.Throws<InvalidOperationException>(() => dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true));
    }

    [Fact]
    public void CompleteStockCommit_CompleteOrder_Finalizes()
    {
        var dispense = Create();
        dispense.BeginStockCommit();

        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);

        Assert.Equal(DispenseStatus.Finalized, dispense.Status);
        Assert.NotNull(dispense.FinalizedAt);
        Assert.True(dispense.IsFinal);
    }

    [Fact]
    public void CompleteStockCommit_RemainingQuantity_MarksPartiallyFinalized()
    {
        var dispense = Create();
        dispense.BeginStockCommit();

        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: false);

        Assert.Equal(DispenseStatus.PartiallyFinalized, dispense.Status);
        Assert.True(dispense.IsFinal);
    }

    [Fact]
    public void FailStockCommit_KeepsTheDispenseVisibleForRecovery()
    {
        var dispense = Create();
        dispense.BeginStockCommit();

        dispense.FailStockCommit("Inventory timed out");

        Assert.Equal(DispenseStatus.FailedStockCommit, dispense.Status);
        Assert.Equal("Inventory timed out", dispense.StockCommitError);
        Assert.False(dispense.IsFinal);
    }

    [Fact]
    public void FailStockCommit_ThenRetry_ClearsTheError()
    {
        var dispense = Create();
        dispense.BeginStockCommit();
        dispense.FailStockCommit("Inventory timed out");

        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);

        Assert.Equal(DispenseStatus.Finalized, dispense.Status);
        Assert.Null(dispense.StockCommitError);
    }

    [Fact]
    public void Cancel_AfterFinalization_Throws()
    {
        var dispense = Create();
        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);

        Assert.Throws<InvalidOperationException>(dispense.Cancel);
    }

    [Fact]
    public void MarkReversed_OnADraft_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => Create().MarkReversed(Guid.NewGuid(), "wrong patient", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkReversed_OnAFinalizedDispense_RecordsWhoWhyAndTheWitness()
    {
        var dispense = Create();
        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);
        var pharmacist = Guid.NewGuid();
        var witness = Guid.NewGuid();
        var at = DateTimeOffset.UtcNow;

        dispense.MarkReversed(pharmacist, "  wrong patient ", at, witness);

        Assert.Equal(DispenseStatus.Reversed, dispense.Status);
        Assert.Equal(pharmacist, dispense.ReversedByUserId);
        Assert.Equal(witness, dispense.ReversalWitnessUserId);
        Assert.Equal(at, dispense.ReversedAt);
        Assert.Equal("wrong patient", dispense.ReversalReason);
        Assert.Contains(dispense.DomainEvents, e => e is DispenseReversedDomainEvent);
    }

    [Fact]
    public void MarkReversed_WithoutAReason_OrWithThePharmacistAsWitness_Throws()
    {
        var dispense = Create();
        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);
        var pharmacist = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => dispense.MarkReversed(pharmacist, " ", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => dispense.MarkReversed(pharmacist, "reason", DateTimeOffset.UtcNow, pharmacist));
        Assert.NotEqual(DispenseStatus.Reversed, dispense.Status);
    }
}

public class DispenseLineTests
{
    private static DispenseLine Create(decimal quantity = 10m) =>
        DispenseLine.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity);

    [Fact]
    public void Create_DerivesAStableStockSourceKey()
    {
        var line = Create();

        Assert.Equal($"PHARM-DL-{line.Id:N}", line.StockSourceKey);
    }

    [Fact]
    public void Create_WithoutInventoryItem_Throws()
    {
        Assert.Throws<ArgumentException>(() => DispenseLine.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, 10m));
    }

    [Fact]
    public void Create_WithNonPositiveQuantity_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(quantity: 0m));
    }

    [Fact]
    public void AttachInventoryTransaction_IsIdempotentForTheSameTransaction()
    {
        var line = Create();
        var transactionId = Guid.NewGuid();

        line.AttachInventoryTransaction(transactionId);
        line.AttachInventoryTransaction(transactionId);

        Assert.Equal(transactionId, line.InventoryTransactionId);
    }

    [Fact]
    public void AttachInventoryTransaction_WithADifferentTransaction_Throws()
    {
        // Two movements for one line would mean the stock left the shelf twice.
        var line = Create();
        line.AttachInventoryTransaction(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => line.AttachInventoryTransaction(Guid.NewGuid()));
    }

    [Fact]
    public void StampLot_RecordsTraceability()
    {
        var line = Create();

        line.StampLot(" LOT-42 ", new DateOnly(2027, 1, 31));

        Assert.Equal("LOT-42", line.LotNumber);
        Assert.Equal(new DateOnly(2027, 1, 31), line.ExpiryDate);
    }
}

public class PharmacyVerificationTests
{
    [Fact]
    public void Create_RejectedWithoutAReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => PharmacyVerification.Create(
            Guid.NewGuid(), 1, Guid.NewGuid(), VerificationOutcome.NotVerified, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_RejectedWithAReason_Succeeds()
    {
        var verification = PharmacyVerification.Create(
            Guid.NewGuid(), 1, Guid.NewGuid(), VerificationOutcome.NotVerified, DateTimeOffset.UtcNow,
            "Dose exceeds the maximum for this weight.");

        Assert.False(verification.ClearsForDispensing);
    }

    [Theory]
    [InlineData(VerificationOutcome.Verified, true)]
    [InlineData(VerificationOutcome.VerifiedWithIntervention, true)]
    [InlineData(VerificationOutcome.ClarificationRequired, false)]
    [InlineData(VerificationOutcome.OnHold, false)]
    public void ClearsForDispensing_OnlyForVerifiedOutcomes(VerificationOutcome outcome, bool expected)
    {
        var verification = PharmacyVerification.Create(
            Guid.NewGuid(), 1, Guid.NewGuid(), outcome, DateTimeOffset.UtcNow, "note");

        Assert.Equal(expected, verification.ClearsForDispensing);
    }
}

public class VerificationIssueTests
{
    private static VerificationIssue Create(VerificationIssueSeverity severity) =>
        VerificationIssue.Create(Guid.NewGuid(), VerificationIssueType.DrugInteraction, severity);

    [Theory]
    [InlineData(VerificationIssueSeverity.Informational, false)]
    [InlineData(VerificationIssueSeverity.Monitor, false)]
    [InlineData(VerificationIssueSeverity.Significant, true)]
    [InlineData(VerificationIssueSeverity.Contraindicated, true)]
    public void RequiresOverrideReason_OnlyForHighSeverity(VerificationIssueSeverity severity, bool expected)
    {
        Assert.Equal(expected, Create(severity).RequiresOverrideReason);
    }

    [Fact]
    public void Override_HighSeverityWithoutACodedReason_Throws()
    {
        var issue = Create(VerificationIssueSeverity.Contraindicated);

        Assert.Throws<ArgumentException>(() => issue.Override(Guid.NewGuid(), DateTimeOffset.UtcNow, null, "proceeding"));
    }

    [Fact]
    public void Override_LowSeverityWithoutAReason_IsAllowed()
    {
        var issue = Create(VerificationIssueSeverity.Informational);

        issue.Override(Guid.NewGuid(), DateTimeOffset.UtcNow, null, null);

        Assert.True(issue.IsOverridden);
        Assert.NotNull(issue.OverriddenAt);
    }

    [Fact]
    public void Override_RecordsWhoAndWhen()
    {
        var issue = Create(VerificationIssueSeverity.Significant);
        var user = Guid.NewGuid();
        var at = DateTimeOffset.UtcNow;

        issue.Override(user, at, Guid.NewGuid(), "Benefit outweighs risk");

        Assert.Equal(user, issue.OverriddenByUserId);
        Assert.Equal(at, issue.OverriddenAt);
    }
}

public class PrescriberClarificationTests
{
    private static PrescriberClarification Create() =>
        PrescriberClarification.Create(
            Guid.NewGuid(), 1, VerificationIssueType.DoseOutOfRange, "Is 2 g intended?",
            Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_StartsOpen()
    {
        Assert.Equal(ClarificationStatus.Open, Create().Status);
    }

    [Fact]
    public void Answer_ClosesTheQuestion()
    {
        var clarification = Create();

        clarification.Answer("Yes, 2 g is intended.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(ClarificationStatus.Answered, clarification.Status);
        Assert.NotNull(clarification.RespondedAt);
    }

    [Fact]
    public void Answer_Twice_Throws()
    {
        var clarification = Create();
        clarification.Answer("Yes.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => clarification.Answer("No.", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Withdraw_AnAnsweredQuestion_Throws()
    {
        var clarification = Create();
        clarification.Answer("Yes.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(clarification.Withdraw);
    }
}
