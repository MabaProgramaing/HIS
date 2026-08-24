using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.ListShiftSwapRequests;

public sealed class ListShiftSwapRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListShiftSwapRequestsQuery, Result<List<ShiftSwapRequestDto>>>
{
    public async Task<Result<List<ShiftSwapRequestDto>>> Handle(ListShiftSwapRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ShiftSwapRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(s => s.RequesterEmployeeId == request.EmployeeId || s.TargetEmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(s => s.Status == request.Status);

        var items = await (
            from s in query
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
            orderby s.CreatedAt descending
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
