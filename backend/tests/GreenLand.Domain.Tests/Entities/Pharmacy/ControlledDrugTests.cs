using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class ControlledDrugRegisterEntryTests
{
    private static ControlledDrugRegisterEntry Create(
        ControlledRegisterEntryType type = ControlledRegisterEntryType.IssueToPatient,
        Guid? witnessId = null,
        Guid? performedBy = null,
        Guid? reasonId = null,
        Guid? reversesEntryId = null,
        decimal quantity = 2m) =>
        ControlledDrugRegisterEntry.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), type, quantity, DateTimeOffset.UtcNow,
            performedBy ?? Guid.NewGuid(), witnessUserId: witnessId, reasonItemId: reasonId,
            reversesEntryId: reversesEntryId);

    [Theory]
    [InlineData(ControlledRegisterEntryType.OpeningBalance, true)]
    [InlineData(ControlledRegisterEntryType.Receipt, true)]
    [InlineData(ControlledRegisterEntryType.ReturnReceived, true)]
    [InlineData(ControlledRegisterEntryType.TransferIn, true)]
    [InlineData(ControlledRegisterEntryType.IssueToPatient, false)]
    [InlineData(ControlledRegisterEntryType.IssueToWard, false)]
    [InlineData(ControlledRegisterEntryType.Waste, false)]
    [InlineData(ControlledRegisterEntryType.Destruction, false)]
    [InlineData(ControlledRegisterEntryType.TransferOut, false)]
    public void SignedQuantity_FollowsTheEntryType(ControlledRegisterEntryType type, bool inbound)
    {
        var witness = type.RequiresWitness() ? Guid.NewGuid() : (Guid?)null;
        var reason = type.RequiresWitness() ? Guid.NewGuid() : (Guid?)null;
        var reverses = type is ControlledRegisterEntryType.ReversalAdjustment ? Guid.NewGuid() : (Guid?)null;

        var entry = Create(type, witness, reasonId: reason, reversesEntryId: reverses, quantity: 3m);

        Assert.Equal(inbound ? 3m : -3m, entry.SignedQuantity);
    }

    [Fact]
    public void Create_WithNegativeQuantity_Throws()
    {
        // Direction comes from the entry type, so a sign error cannot hide in the quantity.
        Assert.Throws<ArgumentException>(() => Create(quantity: -1m));
    }

    [Theory]
    [InlineData(ControlledRegisterEntryType.Waste)]
    [InlineData(ControlledRegisterEntryType.Destruction)]
    [InlineData(ControlledRegisterEntryType.CountAdjustment)]
    public void Create_WitnessedTypeWithoutAWitness_Throws(ControlledRegisterEntryType type)
    {
        Assert.Throws<ArgumentException>(() => Create(type, witnessId: null, reasonId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_WitnessedTypeWithoutAReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(
            ControlledRegisterEntryType.Waste, witnessId: Guid.NewGuid(), reasonId: null));
    }

    [Fact]
    public void Create_WitnessIsThePerformer_Throws()
    {
        var user = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Create(
            ControlledRegisterEntryType.Waste, witnessId: user, performedBy: user, reasonId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_ReversalWithoutNamingWhatItReverses_Throws()
    {
        // That is what makes it a correction rather than a new event.
        Assert.Throws<ArgumentException>(() => Create(
            ControlledRegisterEntryType.ReversalAdjustment, witnessId: Guid.NewGuid(),
            reasonId: Guid.NewGuid(), reversesEntryId: null));
    }

    [Fact]
    public void Create_IssueNeedsNoWitnessOrReason()
    {
        var entry = Create(ControlledRegisterEntryType.IssueToPatient);

        Assert.Null(entry.WitnessUserId);
        Assert.Equal(-2m, entry.SignedQuantity);
    }
}

public class ControlledDrugReconciliationTests
{
    private static ControlledDrugReconciliation Create(
        decimal opening = 10m,
        decimal expected = 8m,
        decimal counted = 8m,
        Guid? counterId = null,
        Guid? witnessId = null) =>
        ControlledDrugReconciliation.Create(
            "CDREC-2026-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            opening, expected, counted, counterId ?? Guid.NewGuid(), witnessId ?? Guid.NewGuid());

    [Fact]
    public void Create_MatchingCount_IsBalanced()
    {
        var reconciliation = Create(expected: 8m, counted: 8m);

        Assert.Equal(ControlledReconciliationStatus.Balanced, reconciliation.Status);
        Assert.True(reconciliation.IsBalanced);
        Assert.Equal(0m, reconciliation.Variance);
    }

    [Fact]
    public void Create_ShortfallIsDiscrepantWithANegativeVariance()
    {
        var reconciliation = Create(expected: 8m, counted: 6m);

        Assert.Equal(ControlledReconciliationStatus.Discrepant, reconciliation.Status);
        Assert.Equal(-2m, reconciliation.Variance);
    }

    [Fact]
    public void Create_SurplusIsAlsoADiscrepancy()
    {
        // A surplus is not good news -- it means something was not recorded.
        var reconciliation = Create(expected: 8m, counted: 9m);

        Assert.Equal(ControlledReconciliationStatus.Discrepant, reconciliation.Status);
        Assert.Equal(1m, reconciliation.Variance);
    }

    [Fact]
    public void Create_WitnessIsTheCounter_Throws()
    {
        var user = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Create(counterId: user, witnessId: user));
    }

    [Fact]
    public void Create_WithoutAWitness_Throws()
    {
        Assert.Throws<ArgumentException>(() => ControlledDrugReconciliation.Create(
            "CDREC-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(8), 0m, 0m, 0m, Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Create_WithAnInvertedPeriod_Throws()
    {
        Assert.Throws<ArgumentException>(() => ControlledDrugReconciliation.Create(
            "CDREC-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(-1), 0m, 0m, 0m, Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Close_ADiscrepantCountWithAnUnresolvedVariance_Throws()
    {
        // Closing it would bury the variance -- the one thing the register exists to prevent.
        var reconciliation = Create(expected: 8m, counted: 6m);

        Assert.Throws<InvalidOperationException>(
            () => reconciliation.Close(DateTimeOffset.UtcNow, discrepancyResolved: false));
    }

    [Fact]
    public void Close_ADiscrepantCountOnceResolved_Succeeds()
    {
        var reconciliation = Create(expected: 8m, counted: 6m);

        reconciliation.Close(DateTimeOffset.UtcNow, discrepancyResolved: true);

        Assert.Equal(ControlledReconciliationStatus.Closed, reconciliation.Status);
        Assert.NotNull(reconciliation.ClosedAt);
    }

    [Fact]
    public void Close_ABalancedCount_NeedsNoResolution()
    {
        var reconciliation = Create(expected: 8m, counted: 8m);

        reconciliation.Close(DateTimeOffset.UtcNow, discrepancyResolved: false);

        Assert.Equal(ControlledReconciliationStatus.Closed, reconciliation.Status);
    }

    [Fact]
    public void Close_Twice_Throws()
    {
        var reconciliation = Create();
        reconciliation.Close(DateTimeOffset.UtcNow, discrepancyResolved: true);

        Assert.Throws<InvalidOperationException>(
            () => reconciliation.Close(DateTimeOffset.UtcNow, discrepancyResolved: true));
    }
}

public class ControlledDrugDiscrepancyTests
{
    private static ControlledDrugDiscrepancy Create(decimal variance = -2m) =>
        ControlledDrugDiscrepancy.Create(
            "CDDISC-2026-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            variance, Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_StartsOpen()
    {
        var discrepancy = Create();

        Assert.Equal(ControlledDiscrepancyStatus.Open, discrepancy.Status);
        Assert.True(discrepancy.IsShortfall);
        Assert.False(discrepancy.IsResolved);
    }

    [Fact]
    public void Create_WithZeroVariance_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(variance: 0m));
    }

    [Fact]
    public void AssignOwner_MovesItUnderInvestigation()
    {
        var discrepancy = Create();

        discrepancy.AssignOwner(Guid.NewGuid());

        Assert.Equal(ControlledDiscrepancyStatus.UnderInvestigation, discrepancy.Status);
        Assert.NotNull(discrepancy.OwnerUserId);
    }

    [Fact]
    public void Resolve_WithoutFindings_Throws()
    {
        // "Resolved" with nothing behind it is exactly the outcome the register exists to prevent.
        var discrepancy = Create();

        Assert.Throws<ArgumentException>(() => discrepancy.Resolve(
            Guid.NewGuid(), "  ", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Resolve_WithoutACodedReason_Throws()
    {
        var discrepancy = Create();

        Assert.Throws<ArgumentException>(() => discrepancy.Resolve(
            Guid.Empty, "Recount matched after a recording error was corrected.", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Resolve_RecordsTheTrail()
    {
        var discrepancy = Create();
        discrepancy.AssignOwner(Guid.NewGuid());

        discrepancy.Resolve(
            Guid.NewGuid(), "Waste from the previous shift had not been recorded.",
            Guid.NewGuid(), DateTimeOffset.UtcNow, "storage://evidence/1");

        Assert.True(discrepancy.IsResolved);
        Assert.NotNull(discrepancy.ResolvedAt);
        Assert.Equal("storage://evidence/1", discrepancy.EvidenceReference);
    }

    [Fact]
    public void Escalate_AfterResolution_Throws()
    {
        var discrepancy = Create();
        discrepancy.Resolve(Guid.NewGuid(), "Recount matched.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => discrepancy.Escalate(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Resolve_Twice_Throws()
    {
        var discrepancy = Create();
        discrepancy.Resolve(Guid.NewGuid(), "Recount matched.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => discrepancy.Resolve(
            Guid.NewGuid(), "Something else.", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Escalate_SetsTheEscalationTime()
    {
        var discrepancy = Create();

        discrepancy.Escalate(DateTimeOffset.UtcNow);

        Assert.Equal(ControlledDiscrepancyStatus.Escalated, discrepancy.Status);
        Assert.NotNull(discrepancy.EscalatedAt);
    }
}
