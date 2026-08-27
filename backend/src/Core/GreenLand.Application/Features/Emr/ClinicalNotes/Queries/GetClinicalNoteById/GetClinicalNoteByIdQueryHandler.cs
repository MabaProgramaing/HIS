using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetClinicalNoteById;

public sealed class GetClinicalNoteByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetClinicalNoteByIdQuery, Result<ClinicalNoteDto>>
{
    public async Task<Result<ClinicalNoteDto>> Handle(GetClinicalNoteByIdQuery request, CancellationToken cancellationToken)
    {
        var note = await dbContext.ClinicalNotes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (note is null)
            return Result.Failure<ClinicalNoteDto>(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.Id}' was not found."));

        // Amendments are typically few per note; materialized then ordered client-side to avoid
        // the SQLite test-provider's DateTimeOffset ORDER BY gap (documented in PROGRESS.md) --
        // Postgres would handle the DB-side ordering fine, but this keeps the query portable.
        var amendments = (await dbContext.ClinicalNoteAmendments.AsNoTracking()
            .Where(a => a.ClinicalNoteId == request.Id)
            .Select(a => new ClinicalNoteAmendmentDto(a.Id, a.AmendmentType.ToString(), a.AmendedText, a.Reason, a.AmendedBy, a.AmendedAt))
            .ToListAsync(cancellationToken))
            .OrderBy(a => a.AmendedAt)
            .ToList();

        var dto = new ClinicalNoteDto(
            note.Id, note.PatientId, note.EncounterId, note.NoteType.ToString(), note.TemplateVersionId,
            note.Title, note.NoteText, note.StructuredDataJson, note.Status.ToString(), note.Author, note.AuthoredAt,
            note.SignedBy, note.SignedAt, note.CosignedBy, note.CosignedAt, note.EnteredInErrorReason, amendments);

        return Result.Success(dto);
    }
}
