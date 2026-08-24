namespace GreenLand.Application.Features.Hr.Credentials.DTOs;

public sealed record CredentialVerificationDto(
    Guid Id, Guid CredentialId, string Status, string RequestedBy, DateTimeOffset RequestedAt,
    string? VerificationMethod, string? VerificationSource, string? EvidenceNotes, DateTimeOffset? CompletedAt);
