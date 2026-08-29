using GreenLand.Application.Features.Hr.Offboarding.Commands.CalculateFinalSettlement;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Offboarding;

/// <summary>
/// First test coverage for <see cref="CalculateFinalSettlementCommandHandler"/> itself (as opposed to
/// the pure <c>FinalSettlementCalculator.ComputeAsync</c> already covered by
/// <c>FinalSettlementFullScenarioTests</c>) -- confirmed via grep to have had none before this. Focused
/// on the P1 gap-analysis finding this handler's loan payoff needed: every real
/// <see cref="EmployeeLoan.ApplyInstallment"/> call must also leave a <see cref="LoanLedgerEntry"/> row.
/// </summary>
public sealed class CalculateFinalSettlementCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_ActiveLoanAtClearanceComplete_PostsARepaymentLedgerEntryForTheFullPayoff()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(facility.Id, new DateOnly(2000, 1, 1), 30m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var position = Position.Create("POS-SETTLE", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var hireDate = new DateOnly(2023, 2, 15);
        var lastWorkingDate = new DateOnly(2026, 2, 15);

        var employee = Employee.Create(
            "SETTLE-LEDGER", PersonName.Create("Test", "SettleLedger"), Gender.Female, new DateOnly(1985, 1, 1),
            hireDate, EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            "CTR-SETTLE-LEDGER", employee.Id, position.Id, ContractType.Permanent, hireDate, null, null, null, 3000m, null, null, null);
        contract.Activate();

        _fixture.DbContext.AddRange(position, employee, contract);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var loan = EmployeeLoan.Create(employee.Id, LoanType.EmployeeLoan, 300m, 0m, 1, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var offboardingCase = OffboardingCase.Create(employee.Id, TerminationReason.Resignation, new DateOnly(2026, 1, 15), lastWorkingDate, "Manager");
        offboardingCase.AcknowledgeByManager();
        offboardingCase.CompleteHrReview();
        offboardingCase.StartClearance();
        offboardingCase.CompleteClearanceStage(hasOpenClearances: false);
        _fixture.DbContext.OffboardingCases.Add(offboardingCase);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CalculateFinalSettlementCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(new CalculateFinalSettlementCommand(offboardingCase.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(300.00m, result.Value.Loans);

        var reloadedLoan = _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id);
        Assert.Equal(0m, reloadedLoan.Balance);
        Assert.Equal(LoanStatus.Completed, reloadedLoan.Status);

        var ledgerEntry = Assert.Single(
            _fixture.DbContext.LoanLedgerEntries.AsNoTracking().Where(e => e.LoanId == loan.Id && e.EntryType == LoanLedgerEntryType.Repayment));
        Assert.Equal(300.00m, ledgerEntry.Amount);
        Assert.Equal(lastWorkingDate, ledgerEntry.EffectiveDate);
        Assert.Equal("OffboardingCase", ledgerEntry.ReferenceType);
        Assert.Equal(offboardingCase.Id, ledgerEntry.ReferenceId);
    }

    public void Dispose() => _fixture.Dispose();
}
