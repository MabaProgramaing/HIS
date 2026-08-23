using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForPatient;

public sealed class ListClinicalNotesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalNotesForPatientQuery, Result<CursorPagedResult<ClinicalNoteSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<ClinicalNoteSummaryDto>>> Handle(ListClinicalNotesForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalNotes.AsNoTracking().Where(n => n.PatientId == request.PatientId);

        if (request.NoteType is not null)
            query = query.Where(n => n.NoteType == request.NoteType);

        if (request.Status is not null)
            query = query.Where(n => n.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterNote = await dbContext.ClinicalNotes.AsNoTracking()
                .Where(n => n.Id == request.AfterId)
                .Select(n => new { n.AuthoredAt, n.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterNote is not null)
            {
                query = query.Where(n => n.AuthoredAt < afterNote.AuthoredAt
                    || (n.AuthoredAt == afterNote.AuthoredAt && n.Id.CompareTo(afterNote.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var notes = await query
            .OrderByDescending(n => n.AuthoredAt).ThenBy(n => n.Id)
            .Take(pageSize + 1)
            .Select(n => new ClinicalNoteSummaryDto(n.Id, n.PatientId, n.EncounterId, n.NoteType.ToString(), n.Title, n.Status.ToString(), n.Author, n.AuthoredAt))
            .ToListAsync(cancellationToken);

        var hasMore = notes.Count > pageSize;
        var pageItems = hasMore ? notes.Take(pageSize).ToList() : notes;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ClinicalNoteSummaryDto>(pageItems, nextCursor));
    }
}
