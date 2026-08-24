namespace GreenLand.Application.Features.Hr.Candidates.DTOs;

public sealed record CandidateDocumentDto(
    Guid Id, Guid CandidateId, string DocumentType, string FileName, string ContentType, long FileSizeBytes, string Sha256Hash, DateTimeOffset CreatedAt);
