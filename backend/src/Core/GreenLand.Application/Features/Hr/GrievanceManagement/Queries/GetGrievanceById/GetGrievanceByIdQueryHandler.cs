using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.GetGrievanceById;

/// <summary>Masks every free-text narrative field (spec §81) when the grievance is classified
/// <see cref="ConfidentialityLevel.Restricted"/> and the caller doesn't hold
/// <see cref="GrievanceDto.RestrictedPermissionCode"/> -- a separate tier from the blanket
/// <c>hr:grievances:read</c> this query is otherwise gated on. Records
/// <see cref="AuditEventTypes.HrGrievanceRestrictedContentViewed"/> whenever a caller who holds that
/// permission actually reads a Restricted grievance's real content.</summary>
public sealed class GetGrievanceByIdQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<GetGrievanceByIdQuery, Result<GrievanceDto>>
{
    public async Task<Result<GrievanceDto>> Handle(GetGrievanceByIdQuery request, CancellationToken cancellationToken)
    {
        var grievance = await (
            from g in dbContext.Grievances.AsNoTracking()
            where g.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on g.EmployeeId equals e.Id into eJoin
            from e in eJoin.DefaultIfEmpty()
            join ae in dbContext.Employees.AsNoTracking() on g.AgainstEmployeeId equals ae.Id into aeJoin
            from ae in aeJoin.DefaultIfEmpty()
            join iv in dbContext.Employees.AsNoTracking() on g.InvestigatorId equals iv.Id into ivJoin
            from iv in ivJoin.DefaultIfEmpty()
            select new
            {
                g.Id,
                g.EmployeeId,
                EmployeeName = e == null ? null : e.Name.FirstName + " " + e.Name.LastName,
                g.IsAnonymous,
                g.AgainstEmployeeId,
                AgainstEmployeeName = ae == null ? null : ae.Name.FirstName + " " + ae.Name.LastName,
                g.Category,
                g.Description,
                g.FiledDate,
                g.ConfidentialityLevel,
                g.InvestigatorId,
                InvestigatorName = iv == null ? null : iv.Name.FirstName + " " + iv.Name.LastName,
                g.SlaDueDate,
                g.Status,
                g.EscalationReason,
                g.EscalatedAt,
                g.ResolutionOutcome,
                g.ResolutionNotes,
                g.ResolvedAt,
                g.DismissalReason,
                g.DismissedAt,
                g.IsAppealed,
                g.AppealReason,
                g.AppealFiledAt,
                g.AppealOutcome,
                g.AppealResolvedAt,
                g.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (grievance is null)
            return Result.Failure<GrievanceDto>(Error.NotFound("Grievance.NotFound", $"Grievance '{request.Id}' was not found."));

        var dto = new GrievanceDto(
            grievance.Id, grievance.EmployeeId, grievance.EmployeeName, grievance.IsAnonymous,
            grievance.AgainstEmployeeId, grievance.AgainstEmployeeName, grievance.Category.ToString(),
            grievance.Description, grievance.FiledDate, grievance.ConfidentialityLevel.ToString(),
            grievance.InvestigatorId, grievance.InvestigatorName, grievance.SlaDueDate, grievance.Status.ToString(),
            grievance.EscalationReason, grievance.EscalatedAt, grievance.ResolutionOutcome, grievance.ResolutionNotes,
            grievance.ResolvedAt, grievance.DismissalReason, grievance.DismissedAt, grievance.IsAppealed,
            grievance.AppealReason, grievance.AppealFiledAt, grievance.AppealOutcome, grievance.AppealResolvedAt,
            grievance.CreatedAt);

        if (dto.ConfidentialityLevel != nameof(ConfidentialityLevel.Restricted))
            return Result.Success(dto);

        if (!currentUser.HasPermission(GrievanceDto.RestrictedPermissionCode))
            return Result.Success(dto.WithSensitiveFieldsMasked());

        await auditService.RecordAsync(
            AuditEventTypes.HrGrievanceRestrictedContentViewed, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"grievanceId\":\"{dto.Id}\"}}",
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }
}
