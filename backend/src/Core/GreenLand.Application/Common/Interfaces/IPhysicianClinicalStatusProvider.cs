namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Lets other feature areas (e.g. Emr) consult HR's real credentialing/privileging data in-process,
/// without depending on the Hr feature area's internals directly -- this is what makes the HIS/EMR
/// integration described in spec §131/§132 an honest, synchronously-consistent check against the single
/// shared database rather than a fake external sync job. Implemented by a class in the Hr feature area
/// and registered in <c>DependencyInjection.cs</c>, the same pattern already used for
/// <c>IBusinessRuleEvaluationService</c>.
/// </summary>
public interface IPhysicianClinicalStatusProvider
{
    /// <summary>Null when <paramref name="employeeId"/> does not resolve to a real Employee -- callers
    /// must treat that as "nothing to enforce", not as a failure.</summary>
    Task<PhysicianClinicalStatus?> GetAsync(Guid employeeId, CancellationToken cancellationToken);
}

public sealed record PhysicianClinicalStatus(
    Guid EmployeeId,
    string EmployeeName,
    string EmploymentStatus,
    bool IsActive,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<PhysicianPrivilegeStatus> Privileges);

/// <summary><see cref="Status"/> is the grant's real <c>PrivilegeGrantStatus</c> value, except that an
/// Active grant whose <see cref="EffectiveTo"/> has already passed is reported as "Expired" -- nothing in
/// this codebase yet flips that status automatically via a background job (see
/// <c>PrivilegeHistory.MarkExpired</c>, which is currently dead: no command calls it), so this is computed
/// at read time rather than trusted from the stored column alone.</summary>
public sealed record PhysicianPrivilegeStatus(
    Guid PrivilegeHistoryId,
    Guid ClinicalPrivilegeId,
    string ClinicalPrivilegeName,
    string? Specialty,
    string Status,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
