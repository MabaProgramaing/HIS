namespace GreenLand.Application.Features.Hr.ResignationRequests.DTOs;

public sealed record ResignationRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    DateOnly RequestedLastWorkingDate,
    string? Reason,
    string Status,
    string? DecisionComments,
    Guid? OffboardingCaseId,
    DateTimeOffset CreatedAt);
