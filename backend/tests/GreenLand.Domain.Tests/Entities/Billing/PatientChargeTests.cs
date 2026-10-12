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
