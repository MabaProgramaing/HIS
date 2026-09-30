using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Resolves the caller to an employee, or to nothing (HIS-154).
///
/// <para>
/// <b>The default is "nothing", and that is the honest default</b> rather than a convenience: most tests
/// in this suite run a caller with no HR employee row at all, which is the real shape of a seeded test
/// user. The prescriber gate treats that as "nothing to enforce", so those tests behave exactly as they
/// did before the gate existed — which is the acceptance clause about existing callers being unchanged.
/// </para>
/// </summary>
public sealed class FakeCurrentEmployeeResolver : ICurrentEmployeeResolver
{
    /// <summary>Set to make the caller resolve to this employee. Left null, resolution fails.</summary>
    public Employee? Employee { get; set; }

    public Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Employee is null
            ? Result.Failure<Employee>(Error.Validation("Ess.NoLinkedEmployee", "Your account is not linked to an employee record."))
            : Result.Success(Employee));

    public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not needed by the callers that use this double.");
}

/// <summary>
/// Hands back a prepared clinical status, or null (HIS-154).
///
/// <para>
/// Null is the default for the same reason as above: the real provider returns null for an id that is
/// not an HR-tracked employee, and its own doc comment tells callers to read that as "nothing to
/// enforce, not a failure".
/// </para>
/// </summary>
public sealed class FakePhysicianClinicalStatusProvider : IPhysicianClinicalStatusProvider
{
    public PhysicianClinicalStatus? Status { get; set; }

    /// <summary>Every id this double was asked about — so a test can prove the gate looked up the
    /// EMPLOYEE id and not the AppUser id, which is the mistake that would leave it inert.</summary>
    public List<Guid> Queried { get; } = [];

    public Task<PhysicianClinicalStatus?> GetAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        Queried.Add(employeeId);
        return Task.FromResult(Status);
    }
}
