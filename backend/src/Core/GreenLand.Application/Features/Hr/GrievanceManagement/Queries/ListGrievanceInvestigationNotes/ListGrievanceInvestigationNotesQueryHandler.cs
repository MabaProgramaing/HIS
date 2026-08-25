using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievanceInvestigationNotes;

public sealed class ListGrievanceInvestigationNotesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGrievanceInvestigationNotesQuery, Result<List<GrievanceInvestigationNoteDto>>>
{
    public async Task<Result<List<GrievanceInvestigationNoteDto>>> Handle(ListGrievanceInvestigationNotesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.GrievanceInvestigationNotes.AsNoTracking()
            .Where(n => n.GrievanceId == request.GrievanceId)
            .OrderBy(n => n.RecordedAt)
            .Select(n => new GrievanceInvestigationNoteDto(n.Id, n.GrievanceId, n.Note, n.RecordedBy, n.RecordedAt, n.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
