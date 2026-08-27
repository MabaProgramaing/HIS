namespace GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;

public sealed record WorkAuthorizationDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string AuthorizationType,
    string DocumentNumber,
    string IssuingAuthority,
    string? SponsorName,
    DateOnly? IssueDate,
    DateOnly? ExpirationDate,
    string Status,
    string? Notes,
    int Version,
    Guid? SupersedesWorkAuthorizationId,
    bool IsCurrentVersion,
    DateTimeOffset CreatedAt);
