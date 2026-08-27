namespace GreenLand.Application.Features.Hr.ServiceBreaks.DTOs;

public sealed record ServiceBreakDto(
    Guid Id,
    Guid EmployeeId,
    DateOnly BreakStart,
    DateOnly? BreakEnd,
    string Reason,
    bool CountsAgainstSeniority,
    bool CountsAgainstLeave,
    bool CountsAgainstBenefits,
    bool CountsAgainstEndOfService,
    string? Notes);
