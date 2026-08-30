using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;

/// <summary>
/// Payroll Reports (spec §113), every sub-type scoped to one <see cref="PayrollRun"/>. Summary/Variance
/// reuse <see cref="PayrollRunAggregator"/> instead of re-summing payslips. Tax/SocialSecurity have no
/// structural <see cref="PayrollComponentType"/> of their own -- this build's enum only distinguishes
/// Earning/Deduction/EmployerContribution (statutory tax and social-insurance deductions are ordinary
/// Deduction-type <see cref="PayrollComponent"/> rows HR names however their jurisdiction requires) -- so
/// these two are matched by <see cref="PayslipLine.ComponentCodeSnapshot"/>/<see cref="PayslipLine.ComponentNameSnapshot"/>
/// containing "TAX"/"SOCIAL" (case-insensitive), the only signal this build actually has. Allowances reuses
/// <see cref="WorkforceCosting.WorkforceCostingCalculator"/>'s exact "Earning, not BASIC, not overtime"
/// definition; Overtime reuses its "component's CalculationMethod is OvertimeHoursRate" definition.
///
/// Every per-employee monetary figure (Register's pay columns, each line-report's Amount, BankPayment's
/// Amount) is masked to <see cref="ReportResultDto.RedactedPlaceholder"/> unless the caller holds
/// <see cref="ReportResultDto.SensitiveDataPermissionCode"/> (spec §106 field-level restriction) -- Summary/
/// Variance/SalaryComponents/CostCenterPayroll are left unmasked since they're aggregated across many
/// employees, not individually identifying.
/// </summary>
public sealed class GetPayrollReportQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, ICurrentUserFacilityScopeResolver facilityScopeResolver)
    : IRequestHandler<GetPayrollReportQuery, Result<ReportResultDto>>
{
    private const string BasicComponentCode = "BASIC";

    public async Task<Result<ReportResultDto>> Handle(GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var run = await dbContext.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure<ReportResultDto>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        // Spec §31 row-level scoping: this report is scoped to one PayrollRun rather than a filterable
        // FacilityId, so the restriction is a direct check against the run's own facility instead of the
        // generic FacilityScopeBehavior every other report query opts into via IFacilityScopedReportQuery.
        // A run with no FacilityId (company-wide) is out of scope for a facility-restricted caller too --
        // it can span facilities beyond the one they're allowed to see.
        var restrictedFacilityId = await facilityScopeResolver.ResolveRestrictedFacilityIdAsync(cancellationToken);

        if (restrictedFacilityId is not null && run.FacilityId != restrictedFacilityId)
        {
            return Result.Failure<ReportResultDto>(Error.Forbidden(
                "Reports.FacilityRestricted", "You do not have access to reports for this payroll run's facility."));
        }

        return request.ReportType switch
        {
            PayrollReportType.PayrollRegister => Result.Success(await BuildRegisterAsync(run.Id, request, cancellationToken)),
            PayrollReportType.PayrollSummary => Result.Success(await BuildSummaryAsync(run.Id, request, cancellationToken)),
            PayrollReportType.PayrollVariance => Result.Success(await BuildVarianceAsync(run, request, cancellationToken)),
            PayrollReportType.SalaryComponents => Result.Success(await BuildSalaryComponentsAsync(run.Id, request, cancellationToken)),
            PayrollReportType.Allowances => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, IsAllowance)),
            PayrollReportType.Deductions => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, (l, _) => l.ComponentType == PayrollComponentType.Deduction)),
            PayrollReportType.Overtime => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, IsOvertime)),
            PayrollReportType.BankPayment => Result.Success(await BuildBankPaymentAsync(run.Id, request, cancellationToken)),
            PayrollReportType.Tax => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, (l, _) => IsTextMatch(l, "TAX"))),
            PayrollReportType.SocialSecurity => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, (l, _) => IsTextMatch(l, "SOCIAL"))),
            PayrollReportType.EmployerContributions => Result.Success(await BuildLineReportAsync(run.Id, request, cancellationToken, (l, _) => l.ComponentType == PayrollComponentType.EmployerContribution)),
            PayrollReportType.CostCenterPayroll => Result.Success(await BuildCostCenterPayrollAsync(run.Id, request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported payroll report type."))
        };
    }

    private static bool IsTextMatch(PayslipLine line, string needle) =>
        line.ComponentType == PayrollComponentType.Deduction
        && (line.ComponentCodeSnapshot.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || line.ComponentNameSnapshot.Contains(needle, StringComparison.OrdinalIgnoreCase));

    private async Task<Dictionary<Guid, PayrollCalculationMethod>> GetComponentCalcMethodsAsync(CancellationToken cancellationToken) =>
        await dbContext.PayrollComponents.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.CalculationMethod, cancellationToken);

    private static bool IsOvertime(PayslipLine line, Dictionary<Guid, PayrollCalculationMethod> calcMethods) =>
        line.PayrollComponentId is not null && calcMethods.TryGetValue(line.PayrollComponentId.Value, out var method)
            && method == PayrollCalculationMethod.OvertimeHoursRate;

    private static bool IsAllowance(PayslipLine line, Dictionary<Guid, PayrollCalculationMethod> calcMethods) =>
        line.ComponentType == PayrollComponentType.Earning && line.ComponentCodeSnapshot != BasicComponentCode && !IsOvertime(line, calcMethods);

    private async Task<Dictionary<Guid, (string Name, string OrgUnitName, Guid? CostCenterId)>> GetPayslipEmployeeInfoAsync(
        List<Guid> payslipIds, CancellationToken cancellationToken)
    {
        var info = await (
            from ps in dbContext.Payslips.AsNoTracking()
            where payslipIds.Contains(ps.Id)
            join e in dbContext.Employees.AsNoTracking() on ps.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on ps.PositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { ps.Id, Name = e.Name.FirstName + " " + e.Name.LastName, OrgUnitName = u.Name, p.CostCenterId })
            .ToListAsync(cancellationToken);

        return info.ToDictionary(x => x.Id, x => (x.Name, x.OrgUnitName, x.CostCenterId));
    }

    private async Task<ReportResultDto> BuildRegisterAsync(Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var payslips = await dbContext.Payslips.AsNoTracking()
            .Where(p => p.PayrollRunId == payrollRunId)
            .ToListAsync(cancellationToken);

        var info = await GetPayslipEmployeeInfoAsync(payslips.Select(p => p.Id).ToList(), cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("baseSalary", "Base Salary"), new("currency", "Currency"),
            new("grossEarnings", "Gross Earnings"), new("totalDeductions", "Total Deductions"),
            new("totalEmployerContributions", "Employer Contributions"), new("netPay", "Net Pay"), new("status", "Status")
        };

        // Masks every individually-identifying pay figure together (spec §106) unless the caller holds
        // hr:reports:sensitive:read -- masking some but not all would let one be reverse-derived from the
        // others (e.g. netPay = grossEarnings - totalDeductions + totalEmployerContributions).
        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = payslips.OrderBy(p => info.GetValueOrDefault(p.Id).Name).Select(p => Row(columns,
            info.GetValueOrDefault(p.Id).Name, info.GetValueOrDefault(p.Id).OrgUnitName,
            showSensitive ? p.BaseSalarySnapshot : ReportResultDto.RedactedPlaceholder, p.Currency,
            showSensitive ? p.GrossEarnings : ReportResultDto.RedactedPlaceholder,
            showSensitive ? p.TotalDeductions : ReportResultDto.RedactedPlaceholder,
            showSensitive ? p.TotalEmployerContributions : ReportResultDto.RedactedPlaceholder,
            showSensitive ? p.NetPay : ReportResultDto.RedactedPlaceholder, p.Status.ToString()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildSummaryAsync(Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var totals = await PayrollRunAggregator.GetRunTotalsAsync(dbContext, payrollRunId, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("payrollRunNumber", "Payroll Run"), new("payPeriodStart", "Period Start"), new("payPeriodEnd", "Period End"),
            new("payslipCount", "Employees Paid"), new("currency", "Currency"), new("grossEarnings", "Gross Earnings"), new("totalDeductions", "Total Deductions"),
            new("totalEmployerContributions", "Employer Contributions"), new("netPay", "Net Pay")
        };

        var row = totals is null
            ? Row(columns)
            : Row(columns, totals.PayrollRunNumber, totals.PayPeriodStart, totals.PayPeriodEnd, totals.PayslipCount, totals.Currency,
                totals.GrossEarnings, totals.TotalDeductions, totals.TotalEmployerContributions, totals.NetPay);

        return Paginate(columns, [row], request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildVarianceAsync(PayrollRun run, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var current = await PayrollRunAggregator.GetRunTotalsAsync(dbContext, run.Id, cancellationToken);
        var previous = await PayrollRunAggregator.GetPreviousRunTotalsAsync(dbContext, run.FacilityId, run.PayPeriodStart, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("currentRun", "Current Run"), new("previousRun", "Previous Run"),
            new("currentGross", "Current Gross"), new("previousGross", "Previous Gross"), new("grossVariancePercent", "Gross Variance %"),
            new("currentNet", "Current Net"), new("previousNet", "Previous Net"), new("netVariancePercent", "Net Variance %")
        };

        var row = Row(columns, current?.PayrollRunNumber ?? run.PayrollRunNumber, previous?.PayrollRunNumber,
            current?.GrossEarnings, previous?.GrossEarnings, PayrollRunAggregator.CalculateVariancePercent(current?.GrossEarnings ?? 0, previous?.GrossEarnings),
            current?.NetPay, previous?.NetPay, PayrollRunAggregator.CalculateVariancePercent(current?.NetPay ?? 0, previous?.NetPay));

        return Paginate(columns, [row], request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildSalaryComponentsAsync(Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var payslipIds = await dbContext.Payslips.AsNoTracking().Where(p => p.PayrollRunId == payrollRunId).Select(p => p.Id).ToListAsync(cancellationToken);

        var lines = await dbContext.PayslipLines.AsNoTracking()
            .Where(l => payslipIds.Contains(l.PayslipId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("componentCode", "Component Code"), new("componentName", "Component Name"), new("componentType", "Type"),
            new("employeeCount", "Employees"), new("totalAmount", "Total Amount")
        };

        var data = lines
            .GroupBy(l => (l.ComponentCodeSnapshot, l.ComponentNameSnapshot, l.ComponentType))
            .OrderBy(g => g.Key.ComponentType).ThenByDescending(g => g.Sum(l => l.Amount))
            .Select(g => Row(columns, g.Key.ComponentCodeSnapshot, g.Key.ComponentNameSnapshot, g.Key.ComponentType.ToString(),
                g.Select(l => l.PayslipId).Distinct().Count(), Math.Round(g.Sum(l => l.Amount), 2)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildLineReportAsync(
        Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken,
        Func<PayslipLine, Dictionary<Guid, PayrollCalculationMethod>, bool> predicate)
    {
        var payslipIds = await dbContext.Payslips.AsNoTracking().Where(p => p.PayrollRunId == payrollRunId).Select(p => p.Id).ToListAsync(cancellationToken);

        var lines = await dbContext.PayslipLines.AsNoTracking()
            .Where(l => payslipIds.Contains(l.PayslipId))
            .ToListAsync(cancellationToken);

        var calcMethods = await GetComponentCalcMethodsAsync(cancellationToken);
        var filtered = lines.Where(l => predicate(l, calcMethods)).ToList();

        var info = await GetPayslipEmployeeInfoAsync(filtered.Select(l => l.PayslipId).Distinct().ToList(), cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("componentCode", "Component Code"),
            new("componentName", "Component Name"), new("amount", "Amount")
        };

        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = filtered.OrderBy(l => info.GetValueOrDefault(l.PayslipId).Name).Select(l => Row(columns,
            info.GetValueOrDefault(l.PayslipId).Name, info.GetValueOrDefault(l.PayslipId).OrgUnitName,
            l.ComponentCodeSnapshot, l.ComponentNameSnapshot, showSensitive ? l.Amount : ReportResultDto.RedactedPlaceholder));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildBankPaymentAsync(Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var batches = await dbContext.PayrollBankBatches.AsNoTracking()
            .Where(b => b.PayrollRunId == payrollRunId)
            .ToListAsync(cancellationToken);

        var batchIds = batches.Select(b => b.Id).ToList();
        var batchNumbers = batches.ToDictionary(b => b.Id, b => b.BatchNumber);

        var lines = await dbContext.PayrollBankPaymentLines.AsNoTracking()
            .Where(l => batchIds.Contains(l.PayrollBankBatchId))
            .ToListAsync(cancellationToken);

        var employeeIds = lines.Select(l => l.EmployeeId).Distinct().ToList();
        var employeeNames = await dbContext.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("batchNumber", "Batch Number"), new("amount", "Amount"),
            new("bankAccountNumber", "Bank Account"), new("status", "Status"), new("rejectionReason", "Rejection Reason")
        };

        // Masks the bank account number (spec §176/§124) unless the caller holds hr:employees:pii:read --
        // the same tier EmployeeDto.WithPiiMasked already gates the employee profile's own bank account
        // number behind, reused here rather than minted as a bespoke permission for this report. The payment
        // amount itself is a separate, individually-identifying compensation figure (spec §106), gated
        // behind the report-wide sensitive-data tier instead.
        var showPii = currentUser.HasPermission(EmployeeDto.PiiPermissionCode);
        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = lines.OrderBy(l => employeeNames.GetValueOrDefault(l.EmployeeId, "(unknown)")).Select(l => Row(columns,
            employeeNames.GetValueOrDefault(l.EmployeeId, "(unknown)"), batchNumbers.GetValueOrDefault(l.PayrollBankBatchId, "(unknown)"),
            showSensitive ? l.Amount : ReportResultDto.RedactedPlaceholder,
            showPii ? l.BankAccountNumberSnapshot : SensitiveDataMasker.MaskExceptLast(l.BankAccountNumberSnapshot),
            l.Status.ToString(), l.RejectionReason));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildCostCenterPayrollAsync(Guid payrollRunId, GetPayrollReportQuery request, CancellationToken cancellationToken)
    {
        var payslips = await (
            from ps in dbContext.Payslips.AsNoTracking()
            where ps.PayrollRunId == payrollRunId && ps.Status != PayslipStatus.Voided && ps.Status != PayslipStatus.Reversed
            join p in dbContext.Positions.AsNoTracking() on ps.PositionId equals p.Id
            select new { p.CostCenterId, ps.GrossEarnings, ps.TotalDeductions, ps.TotalEmployerContributions, ps.NetPay })
            .ToListAsync(cancellationToken);

        if (request.CostCenterId is not null)
            payslips = payslips.Where(p => p.CostCenterId == request.CostCenterId).ToList();

        var costCenterIds = payslips.Where(p => p.CostCenterId != null).Select(p => p.CostCenterId!.Value).Distinct().ToList();
        var costCenterNames = await dbContext.CostCenters.AsNoTracking().Where(c => costCenterIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("costCenter", "Cost Center"), new("employeeCount", "Employees"), new("grossEarnings", "Gross Earnings"),
            new("totalDeductions", "Total Deductions"), new("totalEmployerContributions", "Employer Contributions"), new("netPay", "Net Pay")
        };

        var data = payslips
            .GroupBy(p => p.CostCenterId)
            .OrderByDescending(g => g.Sum(p => p.GrossEarnings))
            .Select(g => Row(columns, g.Key is null ? "(No Cost Center)" : costCenterNames.GetValueOrDefault(g.Key.Value, "(unknown)"),
                g.Count(), Math.Round(g.Sum(p => p.GrossEarnings), 2), Math.Round(g.Sum(p => p.TotalDeductions), 2),
                Math.Round(g.Sum(p => p.TotalEmployerContributions), 2), Math.Round(g.Sum(p => p.NetPay), 2)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
