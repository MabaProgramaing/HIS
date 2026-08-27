using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CalculatePayrollRun;

public sealed class CalculatePayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CalculatePayrollRunCommand, Result<int>>
{
    /// <summary>Spec §179 payroll variance control: a first, honest, fixed review threshold -- not a
    /// tuned or admin-configurable business rule, since this codebase has no such mechanism yet and
    /// building one is out of scope for wiring the gate itself.</summary>
    private const decimal GrossVarianceExceptionThresholdPercent = 15m;

    public async Task<Result<int>> Handle(CalculatePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure<int>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status is not (PayrollRunStatus.DataCollection or PayrollRunStatus.Calculated))
            return Result.Failure<int>(Error.Conflict("PayrollRun.NotCalculable", "Only a run in data collection, or already calculated, can be (re)calculated."));

        var employeeQuery =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            where e.IsActive && e.EmploymentStatus == EmploymentStatus.Active
            select new { e.Id, p.FacilityId };

        if (run.FacilityId is not null)
            employeeQuery = employeeQuery.Where(x => x.FacilityId == run.FacilityId);

        var employeeIds = await employeeQuery.Select(x => x.Id).ToListAsync(cancellationToken);

        var exceptionMessages = new List<string>();
        var calculatedCount = 0;

        foreach (var employeeId in employeeIds)
        {
            var result = await PayrollCalculationRunner.CalculateForEmployeeAsync(unitOfWork, dbContext, run, employeeId, cancellationToken);

            if (!result.Success)
            {
                exceptionMessages.Add(result.ExceptionMessage!);
                continue;
            }

            calculatedCount++;

            if (result.ExceptionMessage is not null)
                exceptionMessages.Add(result.ExceptionMessage);
        }

        // Persist every payslip/line write first -- the variance check below reads this run's totals back
        // via PayrollRunAggregator's own fresh dbContext query, which cannot see this pass's still-unsaved
        // changes (the same save-before-reread discipline ApproveLeaveRequestCommandHandler already applies
        // before its own post-approval recalculation).
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var currentTotals = await PayrollRunAggregator.GetRunTotalsAsync(dbContext, run.Id, cancellationToken);
        var previousTotals = await PayrollRunAggregator.GetPreviousRunTotalsAsync(dbContext, run.FacilityId, run.PayPeriodStart, cancellationToken);
        var grossVariancePercent = PayrollRunAggregator.CalculateVariancePercent(currentTotals?.GrossEarnings ?? 0, previousTotals?.GrossEarnings);

        if (grossVariancePercent is { } percent && Math.Abs(percent) > GrossVarianceExceptionThresholdPercent)
        {
            exceptionMessages.Add(
                $"Gross payroll changed {percent:0.0}% versus the immediately preceding run for this facility, exceeding the {GrossVarianceExceptionThresholdPercent:0}% review threshold.");
        }

        run.Calculate(exceptionMessages.Count > 0, string.Join(" | ", exceptionMessages));
        repository.Update(run);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(calculatedCount);
    }
}
