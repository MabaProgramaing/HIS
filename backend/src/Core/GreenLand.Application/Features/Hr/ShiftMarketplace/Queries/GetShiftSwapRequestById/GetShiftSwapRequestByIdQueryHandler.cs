using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.GetShiftSwapRequestById;

public sealed class GetShiftSwapRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetShiftSwapRequestByIdQuery, Result<ShiftSwapRequestDto>>
{
    public async Task<Result<ShiftSwapRequestDto>> Handle(GetShiftSwapRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from s in dbContext.ShiftSwapRequests.AsNoTracking()
            where s.Id == request.Id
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
            select new ShiftSwapRequestDto(
                s.Id, s.Type.ToString(), s.RequesterEmployeeId, requester.Name.FirstName + " " + requester.Name.LastName,
                s.RequesterEntryId, requesterEntry.EntryDate, requesterShift.Name,
                s.TargetEmployeeId!.Value, target.Name.FirstName + " " + target.Name.LastName,
                s.TargetEntryId, targetEntry != null ? targetEntry.EntryDate : (DateOnly?)null, targetShift != null ? targetShift.Name : null,
                s.Reason, s.Status.ToString(), s.DecidedByEmployeeId,
                decider != null ? decider.Name.FirstName + " " + decider.Name.LastName : null, s.DecisionComments, s.DecidedAt, s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ShiftSwapRequestDto>(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
