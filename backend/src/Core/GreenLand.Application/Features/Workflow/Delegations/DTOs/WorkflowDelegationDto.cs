namespace GreenLand.Application.Features.Workflow.Delegations.DTOs;

public sealed record WorkflowDelegationDto(
    Guid Id,
    Guid DelegatorId,
    string DelegatorUsername,
    Guid DelegateId,
    string DelegateUsername,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? SourceModule,
    string? Reason,
    string Status);
