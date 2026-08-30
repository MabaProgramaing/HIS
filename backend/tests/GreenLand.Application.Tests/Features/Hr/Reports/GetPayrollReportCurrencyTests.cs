using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Reports;

/// <summary>
/// First-ever coverage for <see cref="GetPayrollReportQueryHandler"/>, scoped narrowly to the new
/// "currency" column (spec §17/§48.1 "Totals by currency") rather than every one of its 12 report types --
/// that broader gap predates this change and is out of scope here.
/// </summary>
public sealed class GetPayrollReportCurrencyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task PayrollRegister_ShowsEachPayslipsOwnCurrency()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital, currency: "EUR");
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var run = PayrollRun.Create("PR1", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        var payslip = Payslip.Create(run.Id, employee.Id, position.Id, 3000m, currency: "usd");

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, run, payslip);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPayrollReportQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeCurrentUserFacilityScopeResolver());
        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.PayrollRegister, run.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("USD", row["currency"]);
    }

    [Fact]
    public async Task PayrollSummary_ShowsTheRunsFacilityCurrency()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital, currency: "EUR");
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var run = PayrollRun.Create("PR1", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        var payslip = Payslip.Create(run.Id, employee.Id, position.Id, 3000m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, run, payslip);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPayrollReportQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeCurrentUserFacilityScopeResolver());
        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.PayrollSummary, run.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("EUR", row["currency"]);
    }

    public void Dispose() => _fixture.Dispose();
}
