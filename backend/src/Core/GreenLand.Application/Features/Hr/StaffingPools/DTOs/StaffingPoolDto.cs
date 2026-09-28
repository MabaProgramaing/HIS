namespace GreenLand.Application.Features.Hr.StaffingPools.DTOs;

public sealed record StaffingPoolDto(Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);

public sealed record StaffingPoolMemberDto(Guid Id, Guid StaffingPoolId, Guid EmployeeId, string EmployeeName, DateTimeOffset JoinedAt, bool IsActive);

public sealed record StaffingPoolEligibleDepartmentDto(Guid Id, Guid StaffingPoolId, Guid OrgUnitId, string OrgUnitName);

public sealed record StaffingPoolDetailDto(
    Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt,
    List<StaffingPoolMemberDto> Members, List<StaffingPoolEligibleDepartmentDto> EligibleDepartments);

/// <summary>What kind of requirement a <see cref="StaffingPoolEligibilityGapDto"/> or a
/// <see cref="StaffingPoolEligibilityWarningDto"/> is about. The two lapse differently: a credential
/// is held by the employee and its loss costs them every department that asks for it, while a
/// competency is assessed against positions and its loss costs them only the departments whose
/// positions require it.</summary>
public enum StaffingPoolRequirementKind { Competency = 1, Credential = 2 }

/// <summary>A requirement this member does not satisfy at all: never held, or held and lapsed. Named
/// rather than worded for the same reason <see cref="StaffingPoolEligibilityWarningDto"/> is -- the
/// caller renders it in Arabic, where "missing competency" and "missing credential" do not share a
/// sentence shape.</summary>
public sealed record StaffingPoolEligibilityGapDto(StaffingPoolRequirementKind Kind, string Requirement);

/// <summary>
/// A requirement this member satisfies today and stops satisfying in <paramref name="DaysRemaining"/> days.
/// <para>
/// A count of days rather than a finished sentence, because the caller renders this in Arabic and a
/// number it can put through its own plural rules survives translation where a server-built English
/// string does not.
/// </para>
/// </summary>
/// <param name="DaysRemaining">Counted from the same "today" the eligibility check used, so it is
/// never negative on a member this response also reports as eligible; 0 means it lapses tonight.</param>
public sealed record StaffingPoolEligibilityWarningDto(
    StaffingPoolRequirementKind Kind, string Requirement, int DaysRemaining);

/// <summary>
/// <see cref="Gaps"/> is empty when <see cref="IsEligible"/> is true; otherwise one entry per
/// missing/expired competency or credential this member is short of for the target department.
/// <para>
/// <see cref="Warnings"/> is the other half of the answer: what they satisfy today and will not
/// satisfy shortly, one entry per requirement expiring inside
/// <see cref="Queries.ListEligibleForDepartment.ListEligibleForDepartmentQueryHandler.ExpiryLookaheadDays"/>.
/// Someone eligible with a licence lapsing next week and someone eligible indefinitely give the same
/// answer to "can they cover this shift" and completely different answers to "who do I put on next
/// month's roster", so a planner is told which is which here rather than finding out when the shift
/// is dropped. Eligibility is unaffected -- a warned member is still eligible, and a blocked member
/// can carry warnings about the requirements they do still hold.
/// </para>
/// </summary>
public sealed record StaffingPoolEligibilityMemberDto(
    Guid EmployeeId, string EmployeeName, bool IsEligible, List<StaffingPoolEligibilityGapDto> Gaps,
    List<StaffingPoolEligibilityWarningDto> Warnings);

public sealed record StaffingPoolEligibilityResultDto(
    Guid StaffingPoolId, Guid OrgUnitId, string OrgUnitName, List<StaffingPoolEligibilityMemberDto> Members);
