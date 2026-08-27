using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Resolves "which employee is the authenticated caller" and "who is on this manager's team" from
/// <see cref="ICurrentUserService.UserId"/> via <see cref="Employee.UserId"/> -- the one hook every
/// ESS/MSS handler must go through instead of trusting a client-supplied employeeId (see the Phase 13
/// design note in the HR roadmap). A caller with no linked employee record (a pure-admin account, or
/// an employee never linked) is a real, expected case, not an error -- callers get a <see cref="Result"/>
/// failure to surface as a normal 4xx, never an exception.
/// </summary>
public interface ICurrentEmployeeResolver
{
    /// <summary>The caller's own employee row, or a failure if unauthenticated or not linked to an employee.</summary>
    Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The caller's own employee row plus every employee whose <see cref="Employee.CurrentManagerId"/>
    /// is that employee (direct reports, one level -- see the Phase 13 MSS team-scoping note). Empty
    /// direct-reports list is valid (not every linked employee manages anyone).
    /// </summary>
    Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken);
}

/// <summary>The resolved manager and the ids of their direct reports (one level), for MSS team-scoping checks.</summary>
public sealed record ManagerTeamContext(Employee Manager, IReadOnlyList<Guid> DirectReportEmployeeIds)
{
    /// <summary>True only for an actual direct report -- the manager's own id is deliberately excluded (that's ESS's scope, not MSS's).</summary>
    public bool Includes(Guid employeeId) => DirectReportEmployeeIds.Contains(employeeId);
}
