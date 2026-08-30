using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeavePolicies;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.RunLeaveAccrual;

/// <summary>
/// The Accrual half of the Leave Policy Engine (spec §47) -- a real, synchronously-callable command, not a
/// fake background job, matching the <c>RecalculateAttendanceCommand</c>/<c>DetectRosterConflictsCommand</c>
/// precedent. For every active <see cref="LeaveType"/> with a matched <see cref="LeavePolicy"/>, computes
/// how many days *should* have accrued by <see cref="RunLeaveAccrualCommand.AsOfDate"/> and posts only the
/// gap versus what has already been posted this policy year -- so calling this repeatedly, or calling it
/// late, is always safe and never double-accrues. Fixed, documented formula (no generic rules engine, same
/// discipline as every other "engine" in this build): Monthly accrues
/// <see cref="LeavePolicy.AccrualAmountPerPeriod"/> once per elapsed calendar month since the later of
/// (policy year start, the employee's hire date); Annual/Upfront accrues the whole
/// <see cref="LeavePolicy.AnnualEntitlementDays"/> once, the first time this runs for that policy year.
/// Matches the policy version in effect on <see cref="RunLeaveAccrualCommand.AsOfDate"/> itself (P1
/// gap-analysis finding), not whichever version is active when this command happens to run -- a late or
/// backfilled run for a past date is never affected by a policy revision made since then.
/// </summary>
public sealed class RunLeaveAccrualCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RunLeaveAccrualCommand, Result<int>>
{
    public async Task<Result<int>> Handle(RunLeaveAccrualCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<int>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;
        int? jobGradeLevel = null;

        if (position?.JobGradeId is not null)
        {
            var jobGrade = await unitOfWork.Repository<JobGrade>().GetByIdAsync(position.JobGradeId.Value, cancellationToken);
            jobGradeLevel = jobGrade?.Level;
        }

        var leaveTypes = await dbContext.LeaveTypes.AsNoTracking().Where(t => t.IsActive).ToListAsync(cancellationToken);
        var policyYear = request.AsOfDate.Year;
        var yearStart = new DateOnly(policyYear, 1, 1);
        var accruedCount = 0;

        foreach (var leaveType in leaveTypes)
        {
            var policy = await LeavePolicyMatcher.MatchAsync(
                dbContext, leaveType.Id, facilityId, employee.EmployeeType, employee.Gender, jobGradeLevel, request.AsOfDate, cancellationToken);

            if (policy is null || !leaveType.IsPaid)
                continue;

            var accrualStart = employee.OriginalHireDate > yearStart ? employee.OriginalHireDate : yearStart;

            if (accrualStart > request.AsOfDate)
                continue;

            var alreadyPosted = await dbContext.LeaveLedgerEntries.AsNoTracking()
                .Where(e => e.EmployeeId == request.EmployeeId && e.LeaveTypeId == leaveType.Id
                    && e.PolicyYear == policyYear && e.EntryType == LeaveLedgerEntryType.Accrual)
                .SumAsync(e => (decimal?)e.Amount, cancellationToken) ?? 0m;

            var targetAccrued = policy.AccrualFrequency == AccrualFrequency.Monthly
                ? MonthsElapsedInclusive(accrualStart, request.AsOfDate) * policy.AccrualAmountPerPeriod
                : policy.AnnualEntitlementDays;

            var toPost = targetAccrued - alreadyPosted;

            if (toPost <= 0)
                continue;

            var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(unitOfWork, request.EmployeeId, leaveType.Id, policyYear, cancellationToken);

            await LeaveLedgerPoster.PostAsync(
                unitOfWork, balance, isNew, LeaveLedgerEntryType.Accrual, toPost, request.AsOfDate, "LeaveAccrual", null, null, cancellationToken);

            accruedCount++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(accruedCount);
    }

    private static int MonthsElapsedInclusive(DateOnly from, DateOnly to)
    {
        var months = ((to.Year - from.Year) * 12) + to.Month - from.Month + 1;
        return Math.Max(0, months);
    }
}
