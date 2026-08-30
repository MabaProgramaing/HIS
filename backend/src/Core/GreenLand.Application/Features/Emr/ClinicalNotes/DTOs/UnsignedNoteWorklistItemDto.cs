namespace GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;

/// <summary>A note written but not yet signed, with the patient identity attached (spec §58).</summary>
public sealed record UnsignedNoteWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string NoteType,
    string Title,
    string Status,
    Guid AuthorId,
    string? AuthorName,
    DateTimeOffset AuthoredAt);
