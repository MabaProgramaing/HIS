namespace GreenLand.Application.Features.Hr.Documents.DTOs;

public sealed record EmployeeDocumentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string DocumentType,
    string? DocumentNumber,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string? Issuer,
    string? Country,
    int Version,
    Guid? SupersedesDocumentId,
    bool IsCurrentVersion,
    string VerificationStatus,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerificationNotes,
    string ConfidentialityLevel,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string Sha256Hash,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    DateTimeOffset CreatedAt)
{
    /// <summary>Permission required to download a document classified <see cref="GreenLand.Domain.Entities.Hr.ConfidentialityLevel.Restricted"/>
    /// (spec §177) -- a separate tier from the blanket <c>hr:documents:read</c> this DTO's queries are
    /// otherwise gated on, the same "own permission tier for a sensitive sub-area" precedent
    /// <c>EmployeeDto.PiiPermissionCode</c> already established. Other confidentiality levels (Public,
    /// Internal, Confidential) stay accessible to anyone holding the base read permission.</summary>
    public const string RestrictedPermissionCode = "hr:documents:restricted:read";
}
