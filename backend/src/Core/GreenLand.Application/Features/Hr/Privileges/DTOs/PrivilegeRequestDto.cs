namespace GreenLand.Application.Features.Hr.Privileges.DTOs;

public sealed record PrivilegeRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid ClinicalPrivilegeId,
    string ClinicalPrivilegeName,
    string PrivilegeType,
    string Justification,
    string? SupportingEvidence,
    string Status,
    string? CurrentApprovalStage,
    DateTimeOffset CreatedAt);
