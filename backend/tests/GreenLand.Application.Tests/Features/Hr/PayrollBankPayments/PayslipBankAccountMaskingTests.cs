using GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankPaymentLines;
using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.PayrollBankPayments;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that a payslip's bank account number was never masked -- both the bank-payment-lines list (the payment
/// batch detail screen) and the payroll bank-payment report returned it unmasked to anyone holding the much
/// broader base read permission. Reuses the exact <c>EmployeeDto.PiiPermissionCode</c>/<c>SensitiveDataMasker</c>
/// tier already established for the employee profile's own bank account number -- it's literally the same
/// account holder's number in a different screen.
/// </summary>
public sealed class PayslipBankAccountMaskingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _batchId;

    public PayslipBankAccountMaskingTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Finance");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Payroll", OrgUnitType.Department);
        var job = Job.Create("J1", "Staff", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        var bankAccount = FacilityBankAccount.Create(facility.Id, "First National", "999888777", null);

        var run = PayrollRun.Create("PR-MASK-1", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), null);
        var batch = PayrollBankBatch.Create(run.Id, "BATCH-MASK-1", bankAccount.Id, bankAccount.BankName, DateTimeOffset.UtcNow);
        var line = PayrollBankPaymentLine.Create(batch.Id, employee.Id, 5000m, "123456789012");

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee, bankAccount, run, batch, line);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _batchId = batch.Id;
    }

    [Fact]
    public async Task ListPaymentLines_WithoutPiiPermission_MasksBankAccountNumber()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:bank-payments:read"] };
        var handler = new ListPayrollBankPaymentLinesQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new ListPayrollBankPaymentLinesQuery(_batchId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value);
        Assert.Equal("********9012", line.BankAccountNumberSnapshot);
    }

    [Fact]
    public async Task ListPaymentLines_WithPiiPermission_ReturnsFullBankAccountNumber()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:bank-payments:read", "hr:employees:pii:read"] };
        var handler = new ListPayrollBankPaymentLinesQueryHandler(_fixture.DbContext, currentUser);

        var result = await handler.Handle(new ListPayrollBankPaymentLinesQuery(_batchId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value);
        Assert.Equal("123456789012", line.BankAccountNumberSnapshot);
    }

    [Fact]
    public async Task BankPaymentReport_WithoutPiiPermission_MasksBankAccountNumber()
    {
        var runId = _fixture.DbContext.PayrollRuns.Single().Id;
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:reports:read"] };
        var handler = new GetPayrollReportQueryHandler(_fixture.DbContext, currentUser, new FakeCurrentUserFacilityScopeResolver());

        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.BankPayment, runId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("********9012", row["bankAccountNumber"]);
    }

    [Fact]
    public async Task BankPaymentReport_WithPiiPermission_ReturnsFullBankAccountNumber()
    {
        var runId = _fixture.DbContext.PayrollRuns.Single().Id;
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:reports:read", "hr:employees:pii:read"] };
        var handler = new GetPayrollReportQueryHandler(_fixture.DbContext, currentUser, new FakeCurrentUserFacilityScopeResolver());

        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.BankPayment, runId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("123456789012", row["bankAccountNumber"]);
    }

    public void Dispose() => _fixture.Dispose();
}
