using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetPhysicianClinicalStatus;

/// <summary>The HR-side read used by both the API (spec §131 -- "HIS should be able to consume" an
/// employee's specialty/status/privileges) and, via <c>IPhysicianClinicalStatusProvider</c>, by Emr's
/// <c>OpenEncounterCommandHandler</c> (spec §132).</summary>
public sealed record GetPhysicianClinicalStatusQuery(Guid EmployeeId) : IQuery<Result<PhysicianClinicalStatusDto>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}

public sealed record PhysicianClinicalStatusDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmploymentStatus,
    bool IsActive,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<PhysicianPrivilegeStatusDto> Privileges);

public sealed record PhysicianPrivilegeStatusDto(
    Guid PrivilegeHistoryId,
    Guid ClinicalPrivilegeId,
    string ClinicalPrivilegeName,
    string? Specialty,
    string Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
