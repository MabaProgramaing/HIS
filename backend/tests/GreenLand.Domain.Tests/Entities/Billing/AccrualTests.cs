using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class AccrualTests
{
    private static Accrual CreateAccrual(AccrualType type = AccrualType.ExpenseAccrual) =>
        Accrual.Create(id => $"ACR-{id:N}", type, Guid.NewGuid(), Guid.NewGuid(), 1000m, new DateOnly(2026, 1, 31), "Test accrual", Guid.NewGuid());

    [Fact]
    public void Create_ValidAccrual_SetsAllFieldsAndStartsPosted()
    {
        var accrualAccountId = Guid.NewGuid();
        var recognitionAccountId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var entryDate = new DateOnly(2026, 1, 31);

        var accrual = Accrual.Create(
            id => $"ACR-{id:N}", AccrualType.ExpenseAccrual, accrualAccountId, recognitionAccountId, 1500m, entryDate, "Unbilled consulting fees", journalEntryId);

        Assert.Equal(AccrualType.ExpenseAccrual, accrual.Type);
        Assert.Equal(accrualAccountId, accrual.AccrualAccountId);
        Assert.Equal(recognitionAccountId, accrual.RecognitionAccountId);
        Assert.Equal(1500m, accrual.Amount);
        Assert.Equal(entryDate, accrual.EntryDate);
        Assert.Equal("Unbilled consulting fees", accrual.Description);
        Assert.Equal(AccrualStatus.Posted, accrual.Status);
        Assert.Equal(journalEntryId, accrual.JournalEntryId);
        Assert.Null(accrual.ReversalJournalEntryId);
        Assert.StartsWith("ACR-", accrual.Number);
    }

    [Fact]
    public void Create_EmptyAccrualAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Accrual.Create(id => $"ACR-{id:N}", AccrualType.ExpenseAccrual, Guid.Empty, Guid.NewGuid(), 1000m, new DateOnly(2026, 1, 31), null, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyRecognitionAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Accrual.Create(id => $"ACR-{id:N}", AccrualType.ExpenseAccrual, Guid.NewGuid(), Guid.Empty, 1000m, new DateOnly(2026, 1, 31), null, Guid.NewGuid()));

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Accrual.Create(id => $"ACR-{id:N}", AccrualType.ExpenseAccrual, Guid.NewGuid(), Guid.NewGuid(), 0m, new DateOnly(2026, 1, 31), null, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Accrual.Create(id => $"ACR-{id:N}", AccrualType.ExpenseAccrual, Guid.NewGuid(), Guid.NewGuid(), 1000m, new DateOnly(2026, 1, 31), null, Guid.Empty));

    [Fact]
    public void MarkReversed_PostedAccrual_SetsReversedStatusAndLink()
    {
        var accrual = CreateAccrual();
        var reversalId = Guid.NewGuid();

        accrual.MarkReversed(reversalId);

        Assert.Equal(AccrualStatus.Reversed, accrual.Status);
        Assert.Equal(reversalId, accrual.ReversalJournalEntryId);
    }

    [Fact]
    public void MarkReversed_AlreadyReversedAccrual_Throws()
    {
        var accrual = CreateAccrual();
        accrual.MarkReversed(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => accrual.MarkReversed(Guid.NewGuid()));
    }

    [Fact]
    public void MarkReversed_EmptyReversalJournalEntryId_Throws()
    {
        var accrual = CreateAccrual();

        Assert.Throws<ArgumentException>(() => accrual.MarkReversed(Guid.Empty));
    }
}
