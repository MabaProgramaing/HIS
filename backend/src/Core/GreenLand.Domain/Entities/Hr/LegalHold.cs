using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A real, enforceable legal hold on one employee's records (spec §52) -- while active, it blocks
/// destructive operations against that employee's data (see <see cref="LegalHoldGuard"/> and its call site
/// in <c>DeleteEmployeeDocumentCommandHandler</c>). <see cref="Reason"/> is genuine narrative (why the hold
/// exists -- litigation, audit, investigation), not a value that could be modeled as reference data.
///
/// Deliberately append-only, not a boolean toggle: once lifted, the record of who placed it, why, and who
/// lifted it (and when) remains -- an auditor asking "was this employee's file ever under hold" must get a
/// real historical answer, not just today's state.</summary>
public sealed class LegalHold : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string Reason { get; private set; } = null!;

    public string? CaseReference { get; private set; }

    public Guid PlacedByUserId { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }

    public Guid? LiftedByUserId { get; private set; }

    public DateTimeOffset? LiftedAt { get; private set; }

    public bool IsActive => LiftedAt is null;

    private LegalHold()
    {
    }

    public static LegalHold Create(Guid employeeId, string reason, string? caseReference, Guid placedByUserId, DateTimeOffset placedAt)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to place a legal hold.", nameof(reason));

        if (placedByUserId == Guid.Empty)
            throw new ArgumentException("The placing user is required.", nameof(placedByUserId));

        return new LegalHold
        {
            EmployeeId = employeeId,
            Reason = reason.Trim(),
            CaseReference = string.IsNullOrWhiteSpace(caseReference) ? null : caseReference.Trim(),
            PlacedByUserId = placedByUserId,
            PlacedAt = placedAt
        };
    }

    public void Lift(Guid liftedByUserId, DateTimeOffset liftedAt)
    {
        if (!IsActive)
            throw new InvalidOperationException("This legal hold has already been lifted.");

        if (liftedByUserId == Guid.Empty)
            throw new ArgumentException("The lifting user is required.", nameof(liftedByUserId));

        LiftedByUserId = liftedByUserId;
        LiftedAt = liftedAt;
    }
}
