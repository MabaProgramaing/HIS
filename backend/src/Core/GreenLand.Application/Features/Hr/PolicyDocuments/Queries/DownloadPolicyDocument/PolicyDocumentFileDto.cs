namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.DownloadPolicyDocument;

public sealed record PolicyDocumentFileDto(Stream Content, string FileName, string ContentType);
