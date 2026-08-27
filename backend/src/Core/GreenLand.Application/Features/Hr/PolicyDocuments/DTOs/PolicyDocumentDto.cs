namespace GreenLand.Application.Features.Hr.PolicyDocuments.DTOs;

public sealed record PolicyDocumentDto(
    Guid Id, string Title, string? Category, string FileName, string ContentType, long FileSizeBytes, bool IsActive, DateTimeOffset CreatedAt);
