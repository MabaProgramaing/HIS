namespace GreenLand.Application.Features.Hr.ComplianceExceptions.DTOs;

public sealed record ComplianceExceptionDto(
    Guid Id,
    string Requirement,
    string Reason,
    Guid ApproverEmployeeId,
    string ApproverEmployeeName,
    string? RiskDescription,
    string? CompensatingControl,
    DateOnly StartDate,
    DateOnly ExpirationDate,
    string Status,
    string? RevocationReason,
    DateTimeOffset? RevokedAt,
    DateTimeOffset CreatedAt);
