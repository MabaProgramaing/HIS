using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssListPendingShiftSwapApprovalsQuery : IQuery<Result<List<ShiftSwapRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListPendingShiftSwapApprovalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListPendingShiftSwapApprovalsQuery, Result<List<ShiftSwapRequestDto>>>
{
    public async Task<Result<List<ShiftSwapRequestDto>>> Handle(MssListPendingShiftSwapApprovalsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<ShiftSwapRequestDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        // A manager cannot decide a swap they are themselves a party to -- ApproveShiftSwapRequest
        // and RejectShiftSwapRequest both refuse it as ShiftSwapRequest.CannotApproveOwnRequest.
        // This list is "what is waiting on me", so one the same API will refuse does not belong in
        // it: it left a request sitting in a queue with two buttons that could only ever fail, and
        // no hint that somebody else has to settle it.
        var managerId = teamResult.Value.Manager.Id;

        var items = await (
            from s in dbContext.ShiftSwapRequests.AsNoTracking()
            where teamIds.Contains(s.RequesterEmployeeId) && s.Status == ShiftSwapStatus.Pending
                && s.RequesterEmployeeId != managerId && s.TargetEmployeeId != managerId
            join requester in dbContext.Employees.AsNoTracking() on s.RequesterEmployeeId equals requester.Id
            join target in dbContext.Employees.AsNoTracking() on s.TargetEmployeeId equals target.Id
            join requesterEntry in dbContext.RosterEntries.AsNoTracking() on s.RequesterEntryId equals requesterEntry.Id
            join requesterShift in dbContext.Shifts.AsNoTracking() on requesterEntry.ShiftId equals requesterShift.Id
            join targetEntry in dbContext.RosterEntries.AsNoTracking() on s.TargetEntryId equals targetEntry.Id into targetEntries
            from targetEntry in targetEntries.DefaultIfEmpty()
            join targetShift in dbContext.Shifts.AsNoTracking() on targetEntry.ShiftId equals targetShift.Id into targetShifts
            from targetShift in targetShifts.DefaultIfEmpty()
            join decider in dbContext.Employees.AsNoTracking() on s.DecidedByEmployeeId equals decider.Id into deciders
            from decider in deciders.DefaultIfEmpty()
            orderby s.CreatedAt
            select new ShiftSwapRequestDto(
                s.Id, s.Type.ToString(), s.RequesterEmployeeId, requester.Name.FirstName + " " + requester.Name.LastName,
                s.RequesterEntryId, requesterEntry.EntryDate, requesterShift.Name,
                s.TargetEmployeeId!.Value, target.Name.FirstName + " " + target.Name.LastName,
                s.TargetEntryId, targetEntry != null ? targetEntry.EntryDate : (DateOnly?)null, targetShift != null ? targetShift.Name : null,
                s.Reason, s.Status.ToString(), s.DecidedByEmployeeId,
                decider != null ? decider.Name.FirstName + " " + decider.Name.LastName : null, s.DecisionComments, s.DecidedAt, s.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
