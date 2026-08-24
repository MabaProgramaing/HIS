namespace GreenLand.Application.Features.Hr.Candidates.Queries.DownloadCandidateDocument;

public sealed record CandidateDocumentFileDto(Stream Content, string FileName, string ContentType);
