using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class JournalEntryTests
{
    private static JournalEntryLine BalancedDebitLine(decimal amount = 100m) =>
        JournalEntryLine.Create(Guid.NewGuid(), amount, 0m, "USD", 1m, amount, 0m);

    private static JournalEntryLine BalancedCreditLine(decimal amount = 100m) =>
        JournalEntryLine.Create(Guid.NewGuid(), 0m, amount, "USD", 1m, 0m, amount);

    private static JournalEntry CreateDraftWithBalancedLines(decimal amount = 100m)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));
        entry.AddLine(BalancedDebitLine(amount));
        entry.AddLine(BalancedCreditLine(amount));
        return entry;
    }

    [Fact]
    public void Create_StartsInDraftStatus()
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Equal(JournalEntryStatus.Draft, entry.Status);
        Assert.Empty(entry.Lines);
    }

    [Fact]
    public void AddLine_AfterSubmit_Throws()
    {
        var entry = CreateDraftWithBalancedLines();
        entry.SubmitForApproval();

        Assert.Throws<InvalidOperationException>(() => entry.AddLine(BalancedDebitLine()));
    }

    [Fact]
    public void SubmitForApproval_WithNoLines_Throws()
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Throws<InvalidOperationException>(() => entry.SubmitForApproval());
    }

    [Fact]
    public void SubmitForApproval_Unbalanced_Throws()
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));
        entry.AddLine(BalancedDebitLine(100m));
        entry.AddLine(BalancedCreditLine(50m));

        Assert.Throws<InvalidOperationException>(() => entry.SubmitForApproval());
    }

    [Fact]
    public void FullLifecycle_Balanced_ReachesPosted()
    {
        var entry = CreateDraftWithBalancedLines();

        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.NotNull(entry.PostedAt);
    }

    [Fact]
    public void Post_WithoutApproval_Throws()
    {
        var entry = CreateDraftWithBalancedLines();

        Assert.Throws<InvalidOperationException>(() => entry.Post(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_WhilePosted_Throws()
    {
        var entry = CreateDraftWithBalancedLines();
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => entry.Cancel());
    }

    [Fact]
    public void Cancel_WhileDraft_Succeeds()
    {
        var entry = CreateDraftWithBalancedLines();

        entry.Cancel();

        Assert.Equal(JournalEntryStatus.Cancelled, entry.Status);
    }

    [Fact]
    public void CreateReversal_OfPostedEntry_SwapsDebitAndCredit()
    {
        var original = CreateDraftWithBalancedLines(100m);
        original.SubmitForApproval();
        original.Approve();
        original.Post(DateTimeOffset.UtcNow);

        var reversal = JournalEntry.CreateReversal(
            original, id => $"JE-REV-{id:N}"[..12], original.FiscalPeriodId, DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Equal(original.Id, reversal.ReversalOfJournalEntryId);
        Assert.Equal(original.Lines.Select(l => l.DebitAmount), reversal.Lines.Select(l => l.CreditAmount));
        Assert.Equal(original.Lines.Select(l => l.CreditAmount), reversal.Lines.Select(l => l.DebitAmount));

        reversal.SubmitForApproval();
        reversal.Approve();
        reversal.Post(DateTimeOffset.UtcNow);
        original.MarkReversed(reversal.Id);

        Assert.Equal(JournalEntryStatus.Reversed, original.Status);
        Assert.Equal(reversal.Id, original.ReversedByJournalEntryId);
    }

    [Fact]
    public void CreateReversal_PreservesLineDimensions()
    {
        var costCenterId = Guid.NewGuid();
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));
        entry.AddLine(JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "USD", 1m, 100m, 0m, description: null, costCenterId: costCenterId));
        entry.AddLine(BalancedCreditLine());
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        var reversal = JournalEntry.CreateReversal(entry, id => $"JE-REV-{id:N}"[..12], entry.FiscalPeriodId, DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Contains(reversal.Lines, l => l.CostCenterId == costCenterId);
    }

    [Fact]
    public void CreateReversal_OfNonPostedEntry_Throws()
    {
        var draft = CreateDraftWithBalancedLines();

        Assert.Throws<InvalidOperationException>(() =>
            JournalEntry.CreateReversal(draft, id => $"JE-REV-{id:N}"[..12], draft.FiscalPeriodId, DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Fact]
    public void CreateReversal_CarriesEveryDimensionAndTheTradingPartner()
    {
        var (company, partner, department, project, branch) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var entry = JournalEntry.Create(id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));
        entry.AddLine(JournalEntryLine.Create(
            Guid.NewGuid(), 100m, 0m, "USD", 1m, 100m, 0m, companyId: company, branchId: branch, departmentId: department, projectId: project,
            intercompanyPartnerId: partner));
        entry.AddLine(BalancedCreditLine());
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        var reversal = JournalEntry.CreateReversal(entry, id => $"JE-{id:N}"[..8], Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));

        var line = reversal.Lines.Single(l => l.CreditAmount == 100m && l.CompanyId is not null);
        Assert.Equal((company, branch, department, project, partner), (line.CompanyId!.Value, line.BranchId!.Value, line.DepartmentId!.Value, line.ProjectId!.Value, line.IntercompanyPartnerId!.Value));
    }

    [Fact]
    public void ATradingPartner_NeedsTheLinesOwnCompany_AndADifferentOne()
    {
        var company = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => JournalEntryLine.Create(Guid.NewGuid(), 1m, 0m, "USD", 1m, 1m, 0m, intercompanyPartnerId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => JournalEntryLine.Create(Guid.NewGuid(), 1m, 0m, "USD", 1m, 1m, 0m, companyId: company, intercompanyPartnerId: company));
    }

    [Fact]
    public void AnIntercompanyCharge_IsBalancedForEachCompany_AndASettlementRunsTheOtherWay()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        IntercompanyTransaction Make(IntercompanyTransactionType type) => IntercompanyTransaction.Create(
            _ => "ICT-1", type, a, b, new DateOnly(2026, 1, 1), Guid.NewGuid(), 50m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        foreach (var type in new[] { IntercompanyTransactionType.Sale, IntercompanyTransactionType.Settlement })
        {
            var legs = Make(type).Legs();
            Assert.All(new[] { a, b }, company =>
                Assert.Equal(legs.Where(l => l.CompanyId == company).Sum(l => l.Debit), legs.Where(l => l.CompanyId == company).Sum(l => l.Credit)));
        }

        var charge = Make(IntercompanyTransactionType.Sale);
        Assert.Equal(50m, charge.Legs().Single(l => l.AccountId == charge.DueFromAccountId).Debit);
        var settlement = Make(IntercompanyTransactionType.Settlement);
        Assert.Equal(50m, settlement.Legs().Single(l => l.AccountId == settlement.DueFromAccountId).Credit);
        Assert.Throws<ArgumentException>(() => IntercompanyTransaction.Create(
            _ => "ICT-2", IntercompanyTransactionType.Sale, a, a, new DateOnly(2026, 1, 1), Guid.NewGuid(), 50m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
    }
}
