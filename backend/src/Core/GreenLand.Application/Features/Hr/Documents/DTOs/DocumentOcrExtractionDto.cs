namespace GreenLand.Application.Features.Hr.Documents.DTOs;

/// <summary>An AI-extracted draft (spec §160 "Document OCR" / "Credential Data Extraction") shaped to match
/// the same metadata fields <see cref="Commands.UploadEmployeeDocument.UploadEmployeeDocumentCommand"/>
/// already accepts (and the equivalent fields on a <see cref="Domain.Entities.Hr.Credential"/>) -- the
/// frontend feeds this into the existing upload/create form for review before saving through the existing,
/// unrelated commands. The AI never writes a document or credential record directly.</summary>
public sealed record DocumentOcrExtractionDto(
    string? DocumentNumber, DateOnly? IssueDate, DateOnly? ExpiryDate, string? Issuer, string? Country);
