using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.LeavePolicies;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.CreateLeaveRequest;

/// <summary>
/// Creates a <see cref="LeaveRequest"/> and, in the same call, matches it to the governing
/// <see cref="LeavePolicy"/>, validates every eligibility/length/attachment rule that policy defines,
/// reserves the balance (for a paid leave type), and submits it for approval -- so a caller only ever sees
/// the request already <see cref="LeaveRequestStatus.Pending"/>, the same one-call shape
/// <c>CreateAttendanceAdjustmentRequestCommand</c> already uses. The request itself still models a real
/// <see cref="LeaveRequestStatus.Draft"/> state (see <see cref="LeaveRequest.Create"/>) -- this handler just
/// never leaves it there.
/// </summary>
public sealed class CreateLeaveRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateLeaveRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        if (request.EndDate < request.StartDate)
            return Result.Failure<Guid>(Error.Validation("LeaveRequest.InvalidDateRange", "End date cannot be before start date."));

        if (request.IsHalfDay && request.EndDate != request.StartDate)
        {
            return Result.Failure<Guid>(Error.Validation(
                "LeaveRequest.HalfDayDateMismatch", "A half-day request must have the same start and end date."));
        }

        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(request.LeaveTypeId, cancellationToken);

        if (leaveType is null)
            return Result.Failure<Guid>(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.LeaveTypeId}' was not found."));

        if (request.AttachmentDocumentId is not null
            && await unitOfWork.Repository<EmployeeDocument>().GetByIdAsync(request.AttachmentDocumentId.Value, cancellationToken) is null)
        {
            return Result.Failure<Guid>(Error.NotFound("EmployeeDocument.NotFound", $"Document '{request.AttachmentDocumentId}' was not found."));
        }

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;
        int? jobGradeLevel = null;

        if (position?.JobGradeId is not null)
        {
            var jobGrade = await unitOfWork.Repository<JobGrade>().GetByIdAsync(position.JobGradeId.Value, cancellationToken);
            jobGradeLevel = jobGrade?.Level;
        }

        var policy = await LeavePolicyMatcher.MatchAsync(
            dbContext, request.LeaveTypeId, facilityId, employee.EmployeeType, employee.Gender, jobGradeLevel, request.StartDate, cancellationToken);

        if (policy is null)
            return Result.Failure<Guid>(Error.Conflict(
                "LeaveRequest.NoPolicy", "No active leave policy is configured for this employee and leave type."));

        if (policy.RequiresProbationComplete)
        {
            var isOnProbation = await dbContext.ProbationRecords.AsNoTracking()
                .AnyAsync(p => p.EmployeeId == request.EmployeeId
                    && (p.Status == ProbationStatus.InProgress || p.Status == ProbationStatus.Extended || p.Status == ProbationStatus.ImprovementPlan),
                    cancellationToken);

            if (isOnProbation)
                return Result.Failure<Guid>(Error.Conflict("LeaveRequest.OnProbation", "This leave type is not available while the employee is still on probation."));
        }

        if (policy.MinServiceMonths is not null)
        {
            var serviceMonths = MonthsBetween(employee.OriginalHireDate, request.StartDate);

            if (serviceMonths < policy.MinServiceMonths)
                return Result.Failure<Guid>(Error.Conflict(
                    "LeaveRequest.InsufficientService", $"This leave type requires at least {policy.MinServiceMonths} month(s) of service."));
        }

        var leaveRequest = LeaveRequest.Create(
            request.EmployeeId, request.LeaveTypeId, request.StartDate, request.EndDate, request.IsHalfDay, request.Reason, request.AttachmentDocumentId);

        var totalDays = request.IsHalfDay
            ? 0.5m
            : await LeaveWorkingDaysCalculator.CountWorkingDaysAsync(
                unitOfWork, dbContext, request.EmployeeId, facilityId, request.StartDate, request.EndDate, cancellationToken);

        if (totalDays <= 0)
            return Result.Failure<Guid>(Error.Validation("LeaveRequest.NoWorkingDays", "The selected date range has no working days to request."));

        if (policy.MinRequestDays is not null && totalDays < policy.MinRequestDays)
            return Result.Failure<Guid>(Error.Validation("LeaveRequest.BelowMinimum", $"This leave type requires at least {policy.MinRequestDays} day(s) per request."));

        if (policy.MaxRequestDays is not null && totalDays > policy.MaxRequestDays)
            return Result.Failure<Guid>(Error.Validation("LeaveRequest.AboveMaximum", $"This leave type allows at most {policy.MaxRequestDays} day(s) per request."));

        if (policy.RequiresAttachmentAboveDays is not null && totalDays > policy.RequiresAttachmentAboveDays && request.AttachmentDocumentId is null)
            return Result.Failure<Guid>(Error.Validation(
                "LeaveRequest.AttachmentRequired", $"An attachment is required for a request longer than {policy.RequiresAttachmentAboveDays} day(s)."));

        LeaveBalance? balance = null;
        var balanceIsNew = false;

        if (leaveType.IsPaid)
        {
            (balance, balanceIsNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(unitOfWork, request.EmployeeId, request.LeaveTypeId, request.StartDate.Year, cancellationToken);
            var projectedRemaining = balance.RemainingBalance - totalDays;

            if (projectedRemaining < 0)
            {
                if (!policy.AllowNegativeBalance)
                    return Result.Failure<Guid>(Error.Conflict("LeaveRequest.InsufficientBalance", "This employee does not have enough remaining leave balance for this request."));

                if (policy.MaxNegativeBalanceDays is not null && -projectedRemaining > policy.MaxNegativeBalanceDays)
                    return Result.Failure<Guid>(Error.Conflict(
                        "LeaveRequest.ExceedsNegativeBalanceLimit", $"This request would exceed the allowed negative balance of {policy.MaxNegativeBalanceDays} day(s)."));
            }
        }

        leaveRequest.SubmitForApproval(totalDays, policy.RequiresHrApproval);

        await unitOfWork.Repository<LeaveRequest>().AddAsync(leaveRequest, cancellationToken);

        if (leaveType.IsPaid && balance is not null)
        {
            await LeaveLedgerPoster.PostAsync(
                unitOfWork, balance, balanceIsNew, LeaveLedgerEntryType.Reservation, totalDays, request.StartDate,
                "LeaveRequest", leaveRequest.Id, null, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(leaveRequest.Id);
    }

    private static int MonthsBetween(DateOnly from, DateOnly to)
    {
        var months = ((to.Year - from.Year) * 12) + to.Month - from.Month;

        if (to.Day < from.Day)
            months--;

        return Math.Max(0, months);
    }
}
