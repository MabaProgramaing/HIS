using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LegalHolds;

/// <summary>Refuses a destructive operation against an employee's records while a legal hold is active,
/// mirroring the static-guard shape already established by <c>LeaveWorkflowRoutingGuard</c> and its siblings
/// -- a plain predicate the calling handler checks and turns into its own <c>Result.Failure</c>.</summary>
public static class LegalHoldGuard
{
    public static Task<bool> IsUnderHoldAsync(IApplicationDbContext dbContext, Guid employeeId, CancellationToken cancellationToken)
        => dbContext.LegalHolds.AsNoTracking().AnyAsync(h => h.EmployeeId == employeeId && h.LiftedAt == null, cancellationToken);
}
