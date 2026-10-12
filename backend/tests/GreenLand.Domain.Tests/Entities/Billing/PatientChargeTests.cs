using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PatientChargeTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static PatientCharge NewCharge(decimal quantity = 5m) =>
        PatientCharge.Create(PatientCharge.PharmacyDispenseLineSource, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity, At);

    [Fact]
    public void Create_RequiresASourceAndAPositiveQuantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewCharge(0m));
        Assert.Throws<ArgumentException>(() =>
            PatientCharge.Create(PatientCharge.PharmacyDispenseLineSource, Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, At));
    }

    [Fact]
    public void ReversalWhileOpen_ShrinksTheCharge_AndWithdrawsItWhenNothingIsLeft()
    {
        var charge = NewCharge(5m);

        charge.ApplyReversal(2m, At);
        Assert.Equal(3m, charge.Quantity);
        Assert.Equal(PatientChargeStatus.Open, charge.Status);

        charge.ApplyReversal(10m, At);
        Assert.Equal(0m, charge.Quantity);
        Assert.Equal(PatientChargeStatus.Reversed, charge.Status);
        Assert.False(charge.ApplyReversal(1m, At));
    }

    [Fact]
    public void ReversalAfterInvoicing_RecordsCreditDue_AndNeverMoreThanWasBilled()
    {
        var charge = NewCharge(4m);
        charge.MarkInvoiced(Guid.NewGuid(), At);

        charge.ApplyReversal(3m, At);
        charge.ApplyReversal(3m, At);

        Assert.Equal(PatientChargeStatus.Invoiced, charge.Status);
        Assert.Equal(4m, charge.Quantity);
        Assert.Equal(4m, charge.CreditDueQuantity);
    }

    [Fact]
    public void ReleasingAnInvoicedCharge_DropsWhatWasAlreadyReturned_AndReopensTheRest()
    {
        var charge = NewCharge(4m);
        charge.MarkInvoiced(Guid.NewGuid(), At);
        charge.ApplyReversal(1m, At);

        charge.ReleaseFromInvoice(At);

        Assert.Equal(PatientChargeStatus.Open, charge.Status);
        Assert.Equal(3m, charge.Quantity);
        Assert.Equal(0m, charge.CreditDueQuantity);
        Assert.Null(charge.SalesInvoiceId);
    }

    [Fact]
    public void OnlyAnOpenChargeCanBeInvoiced()
    {
        var charge = NewCharge();
        charge.MarkInvoiced(Guid.NewGuid(), At);

        Assert.Throws<InvalidOperationException>(() => charge.MarkInvoiced(Guid.NewGuid(), At));
    }
}

public class PatientChargeCreditTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static PatientCharge InvoicedCharge(decimal quantity = 4m)
    {
        var charge = PatientCharge.Create(PatientCharge.PharmacyDispenseLineSource, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity, At);
        charge.MarkInvoiced(Guid.NewGuid(), At);
        return charge;
    }

    [Fact]
    public void ApplyCredit_MovesCreditDueToCredited()
    {
        var charge = InvoicedCharge();
        charge.ApplyReversal(3m, At);

        charge.ApplyCredit(2m);

        Assert.Equal(1m, charge.CreditDueQuantity);
        Assert.Equal(2m, charge.CreditedQuantity);
    }

    [Fact]
    public void ApplyCredit_RefusesMoreThanIsDue_OrACharge_NotYetInvoiced()
    {
        var charge = InvoicedCharge();
        charge.ApplyReversal(1m, At);

        Assert.Throws<ArgumentOutOfRangeException>(() => charge.ApplyCredit(2m));

        var open = PatientCharge.Create(PatientCharge.PharmacyDispenseLineSource, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, At);
        Assert.Throws<InvalidOperationException>(() => open.ApplyCredit(1m));
    }

    [Fact]
    public void UndoCredit_PutsTheQuantityBack()
    {
        var charge = InvoicedCharge();
        charge.ApplyReversal(2m, At);
        charge.ApplyCredit(2m);

        charge.UndoCredit(2m);

        Assert.Equal(2m, charge.CreditDueQuantity);
        Assert.Equal(0m, charge.CreditedQuantity);
    }

    [Fact]
    public void AReturnAfterPartOfItWasCredited_CannotExceedWhatIsStillBilled()
    {
        var charge = InvoicedCharge(4m);
        charge.ApplyReversal(3m, At);
        charge.ApplyCredit(3m);

        charge.ApplyReversal(5m, At);

        Assert.Equal(1m, charge.CreditDueQuantity);
        Assert.Equal(3m, charge.CreditedQuantity);
    }

    [Fact]
    public void ReleasingAnInvoicedCharge_DropsEverythingAlreadyReturned_CreditedOrNot()
    {
        var charge = InvoicedCharge(5m);
        charge.ApplyReversal(2m, At);
        charge.ApplyCredit(1m);

        charge.ReleaseFromInvoice(At);

        Assert.Equal(PatientChargeStatus.Open, charge.Status);
        Assert.Equal(3m, charge.Quantity);
        Assert.Equal(0m, charge.CreditedQuantity);
        Assert.Null(charge.CreditNoteId);
    }
}
