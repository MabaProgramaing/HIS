namespace GreenLand.Application.Features.Hr.Onboarding.DTOs;

public sealed record OnboardingTaskInstanceDto(
    Guid Id,
    string TaskName,
    string? Description,
    string OwnerRole,
    DateOnly DueDate,
    bool IsMandatory,
    string? RequiredEvidence,
    int Sequence,
    string Status,
    DateTimeOffset? CompletedAt,
    string? CompletedBy,
    string? EvidenceNote);
