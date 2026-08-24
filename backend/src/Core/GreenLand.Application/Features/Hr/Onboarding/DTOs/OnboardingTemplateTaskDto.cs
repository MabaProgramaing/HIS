namespace GreenLand.Application.Features.Hr.Onboarding.DTOs;

public sealed record OnboardingTemplateTaskDto(
    Guid Id,
    string TaskName,
    string? Description,
    string OwnerRole,
    int DueDaysFromStart,
    bool IsMandatory,
    string? RequiredEvidence,
    int Sequence);
