namespace GreenLand.Application.Features.Hr.LegalHolds.DTOs;

public sealed record LegalHoldDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string Reason,
    string? CaseReference,
    Guid PlacedByUserId,
    DateTimeOffset PlacedAt,
    Guid? LiftedByUserId,
    DateTimeOffset? LiftedAt,
    bool IsActive);
