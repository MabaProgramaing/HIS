using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.GetLeaveRequestById;

public sealed class GetLeaveRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetLeaveRequestByIdQuery, Result<LeaveRequestDto>>
{
    public async Task<Result<LeaveRequestDto>> Handle(GetLeaveRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.LeaveRequests.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join lt in dbContext.LeaveTypes.AsNoTracking() on r.LeaveTypeId equals lt.Id
            select new LeaveRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.LeaveTypeId, lt.Name, lt.ArabicName,
                r.StartDate, r.EndDate, r.TotalDays, r.IsHalfDay, r.Reason, r.AttachmentDocumentId,
                r.Status.ToString(), r.CurrentStage == null ? null : r.CurrentStage.ToString(),
                r.RejectionReason, r.CancelledAt, r.CancelledReason, r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<LeaveRequestDto>(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.Id}' was not found."));

        // Spec §14 follow-up: the HR-admin detail screen must know when the shared workflow platform
        // already owns this request's decision, so it can show that instead of an Approve/Reject button
        // LeaveWorkflowRoutingGuard would just refuse -- the same reason MSS's pending-approvals list
        // already excludes these requests entirely.
        var isRouted = await LeaveWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, dto.Id, cancellationToken);

        return Result.Success(dto with { IsRoutedThroughWorkflowPlatform = isRouted });
    }
}
