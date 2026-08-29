using GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.DisburseEmployeeLoan;
using GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListLoanLedgerEntries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.LoansAndAdvances;

/// <summary>
/// P1 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md):
/// loans/advances were a single mutable <see cref="EmployeeLoan.Balance"/> field, not an append-only
/// ledger, unlike leave balances (<c>LeaveLedgerPoster</c>). Covers the two handlers this fix touches
/// that had zero prior test coverage: <see cref="DisburseEmployeeLoanCommandHandler"/> and
/// <see cref="ListLoanLedgerEntriesQueryHandler"/>. The third touched call site
/// (<c>PayrollCalculationRunner</c>'s repayment posting) is covered in <c>PayrollCalculationRunnerTests</c>.
/// </summary>
public sealed class LoanLedgerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _employeeId;

    public LoanLedgerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-LOAN", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "LOAN-LEDGER", PersonName.Create("Test", "LoanLedger"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    private EmployeeLoan CreateApprovedLoan(decimal principal = 1200m, int installments = 12)
    {
        var loan = EmployeeLoan.Create(_employeeId, LoanType.EmployeeLoan, principal, 0m, installments, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return loan;
    }

    [Fact]
    public async Task Disburse_ApprovedLoan_PostsADisbursedLedgerEntryForTheFullTotalRepayable()
    {
        var loan = CreateApprovedLoan();

        var handler = new DisburseEmployeeLoanCommandHandler(_fixture.UnitOfWork, _clock);
        var result = await handler.Handle(new DisburseEmployeeLoanCommand(loan.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var ledgerEntry = Assert.Single(
            _fixture.DbContext.LoanLedgerEntries.AsNoTracking().Where(e => e.LoanId == loan.Id));
        Assert.Equal(LoanLedgerEntryType.Disbursed, ledgerEntry.EntryType);
        Assert.Equal(1200m, ledgerEntry.Amount);
        Assert.Equal(_employeeId, ledgerEntry.EmployeeId);
    }

    [Fact]
    public async Task ListLoanLedgerEntries_ReturnsEntriesForThatLoanOnlyInChronologicalOrder()
    {
        var loan = CreateApprovedLoan();
        var otherLoan = CreateApprovedLoan(600m, 6);

        await new DisburseEmployeeLoanCommandHandler(_fixture.UnitOfWork, _clock).Handle(new DisburseEmployeeLoanCommand(loan.Id), CancellationToken.None);
        await new DisburseEmployeeLoanCommandHandler(_fixture.UnitOfWork, _clock).Handle(new DisburseEmployeeLoanCommand(otherLoan.Id), CancellationToken.None);

        var trackedLoan = _fixture.DbContext.EmployeeLoans.Single(l => l.Id == loan.Id);
        trackedLoan.ApplyInstallment(trackedLoan.MonthlyInstallment);
        await GreenLand.Application.Features.Hr.LoansAndAdvances.LoanLedgerPoster.PostAsync(
            _fixture.UnitOfWork, trackedLoan, LoanLedgerEntryType.Repayment, trackedLoan.MonthlyInstallment,
            new DateOnly(2026, 2, 28), "PayrollRun", Guid.NewGuid(), null, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ListLoanLedgerEntriesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new ListLoanLedgerEntriesQuery(loan.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Disbursed", result.Value[0].EntryType);
        Assert.Equal("Repayment", result.Value[1].EntryType);
        Assert.All(result.Value, e => Assert.Equal(loan.Id, e.LoanId));
    }

    public void Dispose() => _fixture.Dispose();
}
