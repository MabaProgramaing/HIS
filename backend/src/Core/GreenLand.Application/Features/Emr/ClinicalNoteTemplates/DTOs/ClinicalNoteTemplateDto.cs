namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.DTOs;

public sealed record ClinicalNoteTemplateDto(
    Guid Id,
    string Name,
    string NoteType,
    string? Specialty,
    string? Department,
    bool RequiresCosignature,
    bool IsActive);

public sealed record ClinicalNoteTemplateVersionDto(
    Guid Id,
    Guid ClinicalNoteTemplateId,
    int VersionNumber,
    string FieldDefinitionsJson,
    DateTimeOffset PublishedAt,
    bool IsActive);
