using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Overtime.Queries.GetOvertimeRequestById;

public sealed class GetOvertimeRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOvertimeRequestByIdQuery, Result<OvertimeRequestDto>>
{
    public async Task<Result<OvertimeRequestDto>> Handle(GetOvertimeRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from o in dbContext.OvertimeRequests.AsNoTracking()
            where o.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on o.EmployeeId equals e.Id
            join rb in dbContext.Employees.AsNoTracking() on o.RequestedByEmployeeId equals rb.Id
            join a in dbContext.Employees.AsNoTracking() on o.ApproverId equals a.Id into approvers
            from a in approvers.DefaultIfEmpty()
            select new OvertimeRequestDto(
                o.Id, o.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, o.RequestedByEmployeeId,
                rb.Name.FirstName + " " + rb.Name.LastName, o.Type.ToString(), o.OvertimeDate, o.RequestedHours,
                o.Reason, o.Status.ToString(), o.ApproverId, a != null ? a.Name.FirstName + " " + a.Name.LastName : null,
                o.ApprovalComments, o.ApprovedAt, o.ValidatedActualMinutes, o.ValidatedAt, o.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OvertimeRequestDto>(Error.NotFound("OvertimeRequest.NotFound", $"Overtime request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
