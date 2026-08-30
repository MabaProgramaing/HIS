using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetUnsignedNoteWorklist;

/// <summary>
/// Cross-patient documentation worklist: notes still in Draft or Completed -- written, but not yet
/// signed (Master EMR Spec §58). Oldest first, because the compliance and continuity risk grows
/// with how long a note stays unsigned. Ordered in memory: DateTimeOffset ordering does not
/// translate on the SQLite test provider.
/// </summary>
public sealed class GetUnsignedNoteWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetUnsignedNoteWorklistQuery, Result<IReadOnlyList<UnsignedNoteWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<UnsignedNoteWorklistItemDto>>> Handle(
        GetUnsignedNoteWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ClinicalNotes.AsNoTracking()
            .Where(note => note.Status == ClinicalNoteStatus.Draft || note.Status == ClinicalNoteStatus.Completed)
            .Join(
                dbContext.Patients.AsNoTracking(),
                note => note.PatientId,
                patient => patient.Id,
                (note, patient) => new UnsignedNoteWorklistItemDto(
                    note.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    note.NoteType.ToString(),
                    note.Title,
                    note.Status.ToString(),
                    note.Author,
                    null,
                    note.AuthoredAt))
            .ToListAsync(cancellationToken);

        var authorIds = items.Select(item => item.AuthorId).Distinct().ToList();

        var authorNames = await dbContext.AppUsers.AsNoTracking()
            .Where(user => authorIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<UnsignedNoteWorklistItemDto>>(
            items
                .Select(item => item with { AuthorName = authorNames.GetValueOrDefault(item.AuthorId) })
                .OrderBy(item => item.AuthoredAt)
                .ToList());
    }
}
