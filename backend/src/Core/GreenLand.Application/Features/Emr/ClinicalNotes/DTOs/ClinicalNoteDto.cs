namespace GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;

public sealed record ClinicalNoteAmendmentDto(
    Guid Id, string AmendmentType, string AmendedText, string Reason, Guid AmendedBy, DateTimeOffset AmendedAt);

public sealed record ClinicalNoteDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    string NoteType,
    Guid? TemplateVersionId,
    string Title,
    string NoteText,
    string? StructuredDataJson,
    string Status,
    Guid Author,
    DateTimeOffset AuthoredAt,
    Guid? SignedBy,
    DateTimeOffset? SignedAt,
    Guid? CosignedBy,
    DateTimeOffset? CosignedAt,
    string? EnteredInErrorReason,
    IReadOnlyList<ClinicalNoteAmendmentDto> Amendments);

public sealed record ClinicalNoteSummaryDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    string NoteType,
    string Title,
    string Status,
    Guid Author,
    DateTimeOffset AuthoredAt);
