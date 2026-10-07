using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One spell of a device being somewhere, in someone's care.
///
/// <para><b>Why a history exists here and not in Billing.</b> Billing's <c>TransferFixedAsset</c>
/// records only the current cost centre and says so plainly: "only the current location is tracked,
/// no separate transfer-history ledger". That is the right call for a GL dimension, where only
/// today's attribution affects the accounts. It is the wrong call for a physical machine: "where was
/// the ultrasound in March" is asked after an infection-control incident, a theft, or a complaint
/// about a missing wheelchair, and the answer has to exist.</para>
///
/// <para><b>One row per spell, closed and superseded, never reopened.</b> Exactly the shape HR's
/// <c>EmployeeAsset</c> settled on — "a returned asset is reissued as a brand-new record, not
/// reopened". A reopened row would quietly rewrite history: the period it was closed for would
/// vanish, taking with it whatever question was being asked about that period.</para>
///
/// <para>Only one spell may be open at a time, which the database enforces with a filtered unique
/// index rather than this type: a machine cannot be in two departments at once, and that invariant
/// is worth having where concurrent writers cannot talk their way around it.</para>
/// </summary>
public sealed class EquipmentAssignment : AuditableEntity
{
    public Guid EquipmentUnitId { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public Guid? RoomId { get; private set; }

    public Guid? CustodianUserId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public Guid AssignedByUserId { get; private set; }

    /// <summary>Null while this is where the device still is.</summary>
    public DateTimeOffset? ReleasedAt { get; private set; }

    public Guid? ReleasedByUserId { get; private set; }

    /// <summary>Why it moved. Free text, because the reasons are narrative and not worth an enum.</summary>
    public string? Reason { get; private set; }

    public bool IsOpen => ReleasedAt is null;

    private EquipmentAssignment()
    {
    }

    public static EquipmentAssignment Open(
        Guid equipmentUnitId,
        Guid assignedByUserId,
        DateTimeOffset assignedAt,
        Guid? orgUnitId = null,
        Guid? roomId = null,
        Guid? custodianUserId = null,
        string? reason = null)
    {
        if (equipmentUnitId == Guid.Empty)
            throw new ArgumentException("The equipment unit is required.", nameof(equipmentUnitId));

        if (assignedByUserId == Guid.Empty)
            throw new ArgumentException("Who assigned it is required.", nameof(assignedByUserId));

        // An assignment naming nowhere and nobody records nothing, and would occupy the one open
        // slot while doing it -- blocking the next real assignment for no benefit.
        if (orgUnitId is null && roomId is null && custodianUserId is null)
            throw new ArgumentException(
                "An assignment needs at least one of a department, a room or a custodian.", nameof(orgUnitId));

        return new EquipmentAssignment
        {
            EquipmentUnitId = equipmentUnitId,
            AssignedByUserId = assignedByUserId,
            AssignedAt = assignedAt,
            OrgUnitId = orgUnitId,
            RoomId = roomId,
            CustodianUserId = custodianUserId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };
    }

    /// <summary>
    /// Closes this spell. Idempotent on purpose: a transfer closes the open assignment and opens the
    /// next one, and a caller that retries after a partial failure should not be told off for
    /// finishing a job that was already half done.
    /// </summary>
    public void Release(Guid releasedByUserId, DateTimeOffset releasedAt, string? reason = null)
    {
        if (releasedByUserId == Guid.Empty)
            throw new ArgumentException("Who released it is required.", nameof(releasedByUserId));

        if (!IsOpen)
            return;

        if (releasedAt < AssignedAt)
            throw new ArgumentException(
                "An assignment cannot be released before it began.", nameof(releasedAt));

        ReleasedAt = releasedAt;
        ReleasedByUserId = releasedByUserId;

        if (!string.IsNullOrWhiteSpace(reason))
            Reason = reason.Trim();
    }
}
