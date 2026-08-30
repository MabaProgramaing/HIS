using GreenLand.Application.Features.Hr.Offboarding.Commands.CloseOffboardingCase;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Offboarding;

/// <summary>
/// P1 gap-analysis finding: closing an offboarding case for a retirement or death used to collapse the
/// employee's <see cref="EmploymentStatus"/> into the generic <see cref="EmploymentStatus.Terminated"/>
/// even though the case's own <see cref="TerminationReason"/> already distinguished them. Confirmed via
/// grep to have had zero test coverage for this handler before this file.
/// </summary>
public sealed class CloseOffboardingCaseCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CloseOffboardingCaseCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);

    private (Employee Employee, OffboardingCase Case) SeedCaseReadyToClose(TerminationReason reason)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-CLOSE", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var lastWorkingDate = new DateOnly(2026, 3, 31);
        var employee = Employee.Create(
            "CLOSE-EMP", PersonName.Create("Test", "Close"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var payrollRun = PayrollRun.Create(
            "PR-CLOSE", facility.Id, PayrollRunType.FinalSettlement, new DateOnly(2026, 3, 1), lastWorkingDate, adjustsPayrollRunId: null);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, payrollRun);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var offboardingCase = OffboardingCase.Create(employee.Id, reason, new DateOnly(2026, 3, 1), lastWorkingDate, "Manager");
        offboardingCase.AcknowledgeByManager();
        offboardingCase.CompleteHrReview();
        offboardingCase.StartClearance();
        offboardingCase.CompleteClearanceStage(hasOpenClearances: false);
        offboardingCase.ApproveFinalSettlement(payrollRun.Id);

        _fixture.DbContext.OffboardingCases.Add(offboardingCase);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee, offboardingCase);
    }

    [Theory]
    [InlineData(TerminationReason.Resignation, EmploymentStatus.Terminated)]
    [InlineData(TerminationReason.Retirement, EmploymentStatus.Retired)]
    [InlineData(TerminationReason.Death, EmploymentStatus.Deceased)]
    public async Task Handle_ClosesCase_SetsEmployeeStatusFromTerminationReason(TerminationReason reason, EmploymentStatus expectedStatus)
    {
        var (employee, offboardingCase) = SeedCaseReadyToClose(reason);

        var command = new CloseOffboardingCaseCommand(offboardingCase.Id, RehireEligible: false, RehireNotes: null, ClosureNotes: null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloadedEmployee = _fixture.DbContext.Employees.Single(e => e.Id == employee.Id);
        Assert.Equal(expectedStatus, reloadedEmployee.EmploymentStatus);

        var reloadedPosition = _fixture.DbContext.Positions.Single(p => p.Id == employee.CurrentPositionId);
        Assert.Equal(PositionStatus.Vacant, reloadedPosition.Status);

        var reloadedCase = _fixture.DbContext.OffboardingCases.Single(c => c.Id == offboardingCase.Id);
        Assert.Equal(OffboardingCaseStatus.Closed, reloadedCase.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
