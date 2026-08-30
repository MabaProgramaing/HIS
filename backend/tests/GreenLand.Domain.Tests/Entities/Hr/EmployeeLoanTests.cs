using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class EmployeeLoanTests
{
    [Fact]
    public void Create_WithNoInterest_ComputesEvenInstallments()
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 1200m, null, 12, DateOnly.FromDateTime(DateTime.UtcNow), null);

        Assert.Equal(1200m, loan.TotalRepayable);
        Assert.Equal(100m, loan.MonthlyInstallment);
        Assert.Equal(1200m, loan.Balance);
        Assert.Equal(LoanStatus.PendingApproval, loan.Status);
    }

    [Fact]
    public void Create_WithFlatInterest_AddsInterestToTotalRepayable()
    {
        // 1000 principal + 10% flat interest = 1100 total, over 10 installments = 110/month.
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.SalaryAdvance, 1000m, 10m, 10, DateOnly.FromDateTime(DateTime.UtcNow), null);

        Assert.Equal(1100m, loan.TotalRepayable);
        Assert.Equal(110m, loan.MonthlyInstallment);
    }

    [Fact]
    public void Create_WithZeroPrincipal_Throws()
    {
        Assert.Throws<ArgumentException>(() => EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmergencyAdvance, 0m, null, 6, DateOnly.FromDateTime(DateTime.UtcNow), null));
    }

    [Fact]
    public void Create_WithZeroInstallments_Throws()
    {
        Assert.Throws<ArgumentException>(() => EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmergencyAdvance, 500m, null, 0, DateOnly.FromDateTime(DateTime.UtcNow), null));
    }

    [Fact]
    public void Create_WithNegativeInterestRate_Throws()
    {
        Assert.Throws<ArgumentException>(() => EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 500m, -1m, 6, DateOnly.FromDateTime(DateTime.UtcNow), null));
    }

    [Fact]
    public void ApplyInstallment_BeforeActive_Throws()
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 1200m, null, 12, DateOnly.FromDateTime(DateTime.UtcNow), null);

        Assert.Throws<InvalidOperationException>(() => loan.ApplyInstallment(100m));
    }

    [Fact]
    public void ApplyInstallment_ReducesBalanceByTheAppliedAmount()
    {
        var loan = ActivateLoan(1200m, null, 12);

        var applied = loan.ApplyInstallment(loan.MonthlyInstallment);

        Assert.Equal(100m, applied);
        Assert.Equal(1100m, loan.Balance);
        Assert.Equal(LoanStatus.Active, loan.Status);
    }

    [Fact]
    public void ApplyInstallment_WhenNominalInstallmentWouldOverdrawTheBalance_CapsAndCompletesTheLoan()
    {
        // 250 / 3 rounds to 83.33/mo -- 3 nominal installments leave a 0.01 rounding remainder still
        // owed (250 - 83.33*3 = 0.01), so a real payroll integration keeps calling this every period
        // until the balance actually reaches zero, rather than assuming exactly N calls always finishes it.
        var loan = ActivateLoan(250m, null, 3);

        loan.ApplyInstallment(loan.MonthlyInstallment);
        loan.ApplyInstallment(loan.MonthlyInstallment);
        loan.ApplyInstallment(loan.MonthlyInstallment);

        Assert.Equal(0.01m, loan.Balance);
        Assert.Equal(LoanStatus.Active, loan.Status);

        // The next period's nominal installment (83.33) would overdraw the 0.01 actually left -- it
        // must cap to exactly what's owed and complete the loan, never deducting more than the balance.
        var finalApplied = loan.ApplyInstallment(loan.MonthlyInstallment);

        Assert.Equal(0.01m, finalApplied);
        Assert.Equal(0m, loan.Balance);
        Assert.Equal(LoanStatus.Completed, loan.Status);
    }

    [Fact]
    public void ApplyInstallment_OnceCompleted_Throws()
    {
        var loan = ActivateLoan(100m, null, 1);

        loan.ApplyInstallment(loan.MonthlyInstallment);

        Assert.Equal(LoanStatus.Completed, loan.Status);
        Assert.Throws<InvalidOperationException>(() => loan.ApplyInstallment(10m));
    }

    [Fact]
    public void ReverseInstallment_OnActiveLoan_CreditsBalanceBack()
    {
        var loan = ActivateLoan(1200m, null, 12);
        loan.ApplyInstallment(loan.MonthlyInstallment);

        loan.ReverseInstallment(100m);

        Assert.Equal(1200m, loan.Balance);
        Assert.Equal(LoanStatus.Active, loan.Status);
    }

    [Fact]
    public void ReverseInstallment_OnCompletedLoan_CreditsBalanceBackAndReopensIt()
    {
        var loan = ActivateLoan(100m, null, 1);
        loan.ApplyInstallment(loan.MonthlyInstallment);
        Assert.Equal(LoanStatus.Completed, loan.Status);

        loan.ReverseInstallment(100m);

        Assert.Equal(100m, loan.Balance);
        Assert.Equal(LoanStatus.Active, loan.Status);
    }

    [Fact]
    public void ReverseInstallment_BeforeActive_Throws()
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 1200m, null, 12, DateOnly.FromDateTime(DateTime.UtcNow), null);

        Assert.Throws<InvalidOperationException>(() => loan.ReverseInstallment(100m));
    }

    [Fact]
    public void ReverseInstallment_WithZeroAmount_Throws()
    {
        var loan = ActivateLoan(1200m, null, 12);

        Assert.Throws<ArgumentException>(() => loan.ReverseInstallment(0m));
    }

    [Fact]
    public void Approve_ThenDisburse_MovesToActive()
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 1000m, null, 10, DateOnly.FromDateTime(DateTime.UtcNow), null);

        loan.Approve("HR Manager", DateTimeOffset.UtcNow);
        Assert.Equal(LoanStatus.Approved, loan.Status);

        loan.Disburse(DateTimeOffset.UtcNow);
        Assert.Equal(LoanStatus.Active, loan.Status);
    }

    [Fact]
    public void Disburse_WithoutApproval_Throws()
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, 1000m, null, 10, DateOnly.FromDateTime(DateTime.UtcNow), null);

        Assert.Throws<InvalidOperationException>(() => loan.Disburse(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_AfterDisbursement_Throws()
    {
        var loan = ActivateLoan(1000m, null, 10);

        Assert.Throws<InvalidOperationException>(() => loan.Cancel("changed my mind"));
    }

    private static EmployeeLoan ActivateLoan(decimal principal, decimal? interestRate, int installments)
    {
        var loan = EmployeeLoan.Create(Guid.NewGuid(), LoanType.EmployeeLoan, principal, interestRate, installments, DateOnly.FromDateTime(DateTime.UtcNow), null);
        loan.Approve("HR Manager", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        return loan;
    }
}
