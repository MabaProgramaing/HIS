using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetOccupationalHealthAssessmentById;

/// <summary>Masks Notes/RestrictionDetails/CancellationReason (spec §82) unless the caller holds
/// <c>hr:occupational-health:details:read</c> -- a separate tier from the blanket
/// <c>hr:occupational-health:read</c> this query is gated on. Records
/// <see cref="AuditEventTypes.HrOccupationalHealthDetailsViewed"/> whenever a caller who holds that
/// permission actually reads the details.</summary>
public sealed class GetOccupationalHealthAssessmentByIdQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<GetOccupationalHealthAssessmentByIdQuery, Result<OccupationalHealthAssessmentDto>>
{
    public async Task<Result<OccupationalHealthAssessmentDto>> Handle(GetOccupationalHealthAssessmentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from a in dbContext.OccupationalHealthAssessments.AsNoTracking()
            where a.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            select new OccupationalHealthAssessmentDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, a.AssessmentType.ToString(),
                a.ScheduledDate, a.Notes, a.Status.ToString(), a.ConductedBy, a.FitnessStatus == null ? null : a.FitnessStatus.ToString(),
                a.RestrictionDetails, a.RestrictionStartDate, a.RestrictionEndDate, a.NextAssessmentDueDate,
                a.CompletedAt, a.CancelledAt, a.CancellationReason, a.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<OccupationalHealthAssessmentDto>(Error.NotFound("OccupationalHealthAssessment.NotFound", $"Assessment '{request.Id}' was not found."));

        if (!currentUser.HasPermission(OccupationalHealthAssessmentDto.DetailsPermissionCode))
            return Result.Success(dto.WithDetailsMasked());

        await auditService.RecordAsync(
            AuditEventTypes.HrOccupationalHealthDetailsViewed, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"assessmentId\":\"{dto.Id}\",\"employeeId\":\"{dto.EmployeeId}\"}}",
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }
}
