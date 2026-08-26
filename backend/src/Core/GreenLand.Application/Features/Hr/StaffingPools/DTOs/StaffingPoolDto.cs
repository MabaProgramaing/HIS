namespace GreenLand.Application.Features.Hr.StaffingPools.DTOs;

public sealed record StaffingPoolDto(Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);

public sealed record StaffingPoolMemberDto(Guid Id, Guid StaffingPoolId, Guid EmployeeId, string EmployeeName, DateTimeOffset JoinedAt, bool IsActive);

public sealed record StaffingPoolEligibleDepartmentDto(Guid Id, Guid StaffingPoolId, Guid OrgUnitId, string OrgUnitName);

public sealed record StaffingPoolDetailDto(
    Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt,
    List<StaffingPoolMemberDto> Members, List<StaffingPoolEligibleDepartmentDto> EligibleDepartments);

/// <summary><see cref="GapReasons"/> is empty when <see cref="IsEligible"/> is true; otherwise one entry per missing/expired competency or credential this member is short of for the target department.</summary>
public sealed record StaffingPoolEligibilityMemberDto(Guid EmployeeId, string EmployeeName, bool IsEligible, List<string> GapReasons);

public sealed record StaffingPoolEligibilityResultDto(
    Guid StaffingPoolId, Guid OrgUnitId, string OrgUnitName, List<StaffingPoolEligibilityMemberDto> Members);
