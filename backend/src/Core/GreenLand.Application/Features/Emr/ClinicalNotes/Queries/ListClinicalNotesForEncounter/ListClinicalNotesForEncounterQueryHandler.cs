using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForEncounter;

public sealed class ListClinicalNotesForEncounterQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalNotesForEncounterQuery, Result<IReadOnlyList<ClinicalNoteSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalNoteSummaryDto>>> Handle(ListClinicalNotesForEncounterQuery request, CancellationToken cancellationToken)
    {
        // Ordered client-side, not via the DB: this query is never paginated (one encounter has
        // few notes), so materializing then sorting costs nothing and avoids the SQLite test
        // provider's DateTimeOffset ORDER BY gap documented in PROGRESS.md -- Postgres would
        // handle DB-side ordering fine, this just keeps the query portable for tests too.
        var notes = (await dbContext.ClinicalNotes.AsNoTracking()
            .Where(n => n.EncounterId == request.EncounterId)
            .Select(n => new ClinicalNoteSummaryDto(n.Id, n.PatientId, n.EncounterId, n.NoteType.ToString(), n.Title, n.Status.ToString(), n.Author, n.AuthoredAt))
            .ToListAsync(cancellationToken))
            .OrderByDescending(n => n.AuthoredAt)
            .ToList();

        return Result.Success<IReadOnlyList<ClinicalNoteSummaryDto>>(notes);
    }
}
