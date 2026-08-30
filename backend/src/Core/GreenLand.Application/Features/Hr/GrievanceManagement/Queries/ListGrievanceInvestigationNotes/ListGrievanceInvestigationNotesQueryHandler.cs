using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievanceInvestigationNotes;

/// <summary>Investigation notes have no confidentiality classification of their own -- masked using the
/// parent <see cref="Grievance.ConfidentialityLevel"/> instead (see <see cref="GrievanceDto.RestrictedPermissionCode"/>'s
/// own doc comment), the same way <see cref="Queries.GetGrievanceById.GetGrievanceByIdQueryHandler"/> masks
/// the grievance's own free-text fields.</summary>
public sealed class ListGrievanceInvestigationNotesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<ListGrievanceInvestigationNotesQuery, Result<List<GrievanceInvestigationNoteDto>>>
{
    public async Task<Result<List<GrievanceInvestigationNoteDto>>> Handle(ListGrievanceInvestigationNotesQuery request, CancellationToken cancellationToken)
    {
        var confidentialityLevel = await dbContext.Grievances.AsNoTracking()
            .Where(g => g.Id == request.GrievanceId)
            .Select(g => (ConfidentialityLevel?)g.ConfidentialityLevel)
            .FirstOrDefaultAsync(cancellationToken);

        if (confidentialityLevel is null)
            return Result.Failure<List<GrievanceInvestigationNoteDto>>(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        // Order by Id (time-ordered GUID v7) not RecordedAt -- the SQLite test fixture cannot ORDER BY a
        // DateTimeOffset column, and Id preserves creation order anyway.
        var items = await dbContext.GrievanceInvestigationNotes.AsNoTracking()
            .Where(n => n.GrievanceId == request.GrievanceId)
            .OrderBy(n => n.Id)
            .Select(n => new GrievanceInvestigationNoteDto(n.Id, n.GrievanceId, n.Note, n.RecordedBy, n.RecordedAt, n.CreatedAt))
            .ToListAsync(cancellationToken);

        if (confidentialityLevel != ConfidentialityLevel.Restricted)
            return Result.Success(items);

        if (!currentUser.HasPermission(GrievanceDto.RestrictedPermissionCode))
            return Result.Success(items.Select(n => n.WithNoteMasked()).ToList());

        if (items.Count > 0)
        {
            await auditService.RecordAsync(
                AuditEventTypes.HrGrievanceRestrictedContentViewed, AuditResults.Success,
                actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
                metadata: $"{{\"grievanceId\":\"{request.GrievanceId}\"}}",
                cancellationToken: cancellationToken);
        }

        return Result.Success(items);
    }
}
