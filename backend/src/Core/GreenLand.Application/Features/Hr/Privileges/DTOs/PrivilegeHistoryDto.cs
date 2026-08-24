namespace GreenLand.Application.Features.Hr.Privileges.DTOs;

public sealed record PrivilegeHistoryDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid ClinicalPrivilegeId,
    string ClinicalPrivilegeName,
    Guid? PrivilegeRequestId,
    string Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Restrictions,
    string? Conditions);
