using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Application.Features.Hr.Reports.Queries.GetCredentialingReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetLeaveReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPerformanceReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Reports;

/// <summary>
/// P2 gap-analysis finding (spec §106): "Reports have no field/row-level permission restriction." First
/// test coverage for the new <see cref="ReportResultDto.SensitiveDataPermissionCode"/> masking tier, covering
/// the four report handlers it was added to. Deliberately scoped to the columns actually named by the
/// finding (per-employee pay figures, leave liability, peer-review outcomes, PIP issue narrative) rather than
/// re-testing every one of these handlers' many other report types.
/// </summary>
public sealed class ReportsSensitiveDataMaskingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static (object[] Scaffolding, Position Position, Employee Employee) CreateEmployeeScope()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        return ([organization, facility, jobFamily, job, orgUnit, position, employee], position, employee);
    }

    [Fact]
    public async Task PayrollRegister_MasksPayFiguresWithoutSensitivePermission_ShowsThemWithIt()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var run = PayrollRun.Create("PR1", position.FacilityId, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        var payslip = Payslip.Create(run.Id, employee.Id, position.Id, 3000m);

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.AddRange(run, payslip);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetPayrollReportQueryHandler(_fixture.DbContext, new FakeCurrentUserService { GrantedPermissions = [] }, new FakeCurrentUserFacilityScopeResolver())
            .Handle(new GetPayrollReportQuery(PayrollReportType.PayrollRegister, run.Id), CancellationToken.None);

        Assert.True(masked.IsSuccess);
        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["baseSalary"]);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["netPay"]);

        var unmasked = await new GetPayrollReportQueryHandler(
                _fixture.DbContext, new FakeCurrentUserService { GrantedPermissions = [ReportResultDto.SensitiveDataPermissionCode] },
                new FakeCurrentUserFacilityScopeResolver())
            .Handle(new GetPayrollReportQuery(PayrollReportType.PayrollRegister, run.Id), CancellationToken.None);

        var unmaskedRow = Assert.Single(unmasked.Value.Rows);
        Assert.Equal(3000m, unmaskedRow["baseSalary"]);
    }

    [Fact]
    public async Task PayrollAllowancesLineReport_MasksAmountWithoutSensitivePermission()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var run = PayrollRun.Create("PR1", position.FacilityId, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        var payslip = Payslip.Create(run.Id, employee.Id, position.Id, 3000m);
        var line = PayslipLine.Create(payslip.Id, null, "HOUSING", "Housing Allowance", PayrollComponentType.Earning, 500m);

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.AddRange(run, payslip, line);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetPayrollReportQueryHandler(_fixture.DbContext, new FakeCurrentUserService { GrantedPermissions = [] }, new FakeCurrentUserFacilityScopeResolver())
            .Handle(new GetPayrollReportQuery(PayrollReportType.Allowances, run.Id), CancellationToken.None);

        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["amount"]);
        Assert.Equal("HOUSING", maskedRow["componentCode"]);
    }

    [Fact]
    public async Task CredentialingFppe_MasksFinalDecisionWithoutSensitivePermission()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var reviewer = employee;
        var evaluation = FppeEvaluation.Create(employee.Id, FppeReason.NewPrivilege, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), reviewer.Id, 10);
        evaluation.RecordProgress(10, null, null);
        evaluation.Complete(FppeFinalDecision.Passed, null);

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.Add(evaluation);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetCredentialingReportQueryHandler(
                _fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)),
                new FakeCurrentUserService { GrantedPermissions = [] })
            .Handle(new GetCredentialingReportQuery(CredentialingReportType.Fppe, null, null, 90), CancellationToken.None);

        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["finalDecision"]);

        var unmasked = await new GetCredentialingReportQueryHandler(
                _fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)),
                new FakeCurrentUserService { GrantedPermissions = [ReportResultDto.SensitiveDataPermissionCode] })
            .Handle(new GetCredentialingReportQuery(CredentialingReportType.Fppe, null, null, 90), CancellationToken.None);

        var unmaskedRow = Assert.Single(unmasked.Value.Rows);
        Assert.Equal("Passed", unmaskedRow["finalDecision"]);
    }

    [Fact]
    public async Task CredentialingOppe_MasksOverallResultWithoutSensitivePermission()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var evaluation = OppeEvaluation.Create(employee.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), null, null);
        evaluation.Complete(employee.Id, OppeResult.Satisfactory, new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.Add(evaluation);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetCredentialingReportQueryHandler(
                _fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)),
                new FakeCurrentUserService { GrantedPermissions = [] })
            .Handle(new GetCredentialingReportQuery(CredentialingReportType.Oppe, null, null, 90), CancellationToken.None);

        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["overallResult"]);
    }

    [Fact]
    public async Task PerformancePip_MasksIssueButNotOutcomeWithoutSensitivePermission()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var plan = PerformanceImprovementPlan.Create(
            employee.Id, employee.Id, "Repeated missed deadlines", "Meet all deadlines for two consecutive months", null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1));

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.Add(plan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetPerformanceReportQueryHandler(_fixture.DbContext, new FakeCurrentUserService { GrantedPermissions = [] })
            .Handle(new GetPerformanceReportQuery(PerformanceReportType.Pip, null, null, null, 4.0m, 2.5m, false), CancellationToken.None);

        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["issue"]);
        Assert.Equal("InProgress", maskedRow["outcome"]);
    }

    [Fact]
    public async Task LeaveLiability_MasksDailyRateAndLiabilityWithoutSensitivePermission()
    {
        var (scaffolding, position, employee) = CreateEmployeeScope();
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);
        var balance = LeaveBalance.Create(employee.Id, leaveType.Id, 2026, 10m);
        var contract = EmploymentContract.Create(
            "CN1", employee.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 1, 1), null, null, null,
            3000m, null, null, null);
        contract.Activate();

        _fixture.DbContext.AddRange(scaffolding);
        _fixture.DbContext.AddRange(leaveType, balance, contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var masked = await new GetLeaveReportQueryHandler(
                _fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero)),
                new FakeCurrentUserService { GrantedPermissions = [] })
            .Handle(new GetLeaveReportQuery(LeaveReportType.LeaveLiability, 2026), CancellationToken.None);

        var maskedRow = Assert.Single(masked.Value.Rows);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["dailyRate"]);
        Assert.Equal(ReportResultDto.RedactedPlaceholder, maskedRow["liability"]);
        Assert.Equal(10m, maskedRow["remainingDays"]);
    }

    public void Dispose() => _fixture.Dispose();
}
