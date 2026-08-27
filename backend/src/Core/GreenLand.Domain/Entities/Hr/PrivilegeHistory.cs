using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The record of an employee actually holding a <see cref="ClinicalPrivilege"/> over a period of time (spec §26) -- created once a <see cref="PrivilegeRequest"/> clears its final governance stage. Never destructively overwritten: suspend/revoke close out the period, matching <see cref="EmploymentAssignment"/>'s ledger pattern.</summary>
public sealed class PrivilegeHistory : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid ClinicalPrivilegeId { get; private set; }

    public Guid? PrivilegeRequestId { get; private set; }

    public PrivilegeGrantStatus Status { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public string? Restrictions { get; private set; }

    public string? Conditions { get; private set; }

    private PrivilegeHistory()
    {
    }

    public static PrivilegeHistory Create(
        Guid employeeId, Guid clinicalPrivilegeId, Guid? privilegeRequestId, DateOnly effectiveFrom, string? restrictions, string? conditions)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (clinicalPrivilegeId == Guid.Empty)
            throw new ArgumentException("Clinical privilege is required.", nameof(clinicalPrivilegeId));

        return new PrivilegeHistory
        {
            EmployeeId = employeeId,
            ClinicalPrivilegeId = clinicalPrivilegeId,
            PrivilegeRequestId = privilegeRequestId,
            Status = PrivilegeGrantStatus.Active,
            EffectiveFrom = effectiveFrom,
            Restrictions = string.IsNullOrWhiteSpace(restrictions) ? null : restrictions.Trim(),
            Conditions = string.IsNullOrWhiteSpace(conditions) ? null : conditions.Trim()
        };
    }

    public void Suspend()
    {
        if (Status != PrivilegeGrantStatus.Active)
            throw new InvalidOperationException("Only an active privilege can be suspended.");

        Status = PrivilegeGrantStatus.Suspended;

        AddDomainEvent(new PrivilegeSuspendedDomainEvent(Id, EmployeeId, ClinicalPrivilegeId));
    }

    public void Reinstate()
    {
        if (Status != PrivilegeGrantStatus.Suspended)
            throw new InvalidOperationException("Only a suspended privilege can be reinstated.");

        Status = PrivilegeGrantStatus.Active;
    }

    public void Revoke(DateOnly revokedOn)
    {
        if (Status is PrivilegeGrantStatus.Revoked or PrivilegeGrantStatus.Expired)
            throw new InvalidOperationException("This privilege grant is already closed out.");

        Status = PrivilegeGrantStatus.Revoked;
        EffectiveTo = revokedOn;
    }

    public void MarkExpired(DateOnly expiredOn)
    {
        if (Status is not (PrivilegeGrantStatus.Active or PrivilegeGrantStatus.Suspended))
            throw new InvalidOperationException("Only an active or suspended privilege can expire.");

        Status = PrivilegeGrantStatus.Expired;
        EffectiveTo = expiredOn;
    }
}
