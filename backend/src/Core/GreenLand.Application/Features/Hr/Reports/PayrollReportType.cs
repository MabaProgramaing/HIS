namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Payroll Reports spec §113 lists.</summary>
public enum PayrollReportType
{
    PayrollRegister = 1,
    PayrollSummary = 2,
    PayrollVariance = 3,
    SalaryComponents = 4,
    Allowances = 5,
    Deductions = 6,
    Overtime = 7,
    BankPayment = 8,
    Tax = 9,
    SocialSecurity = 10,
    EmployerContributions = 11,
    CostCenterPayroll = 12
}
