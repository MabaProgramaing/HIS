using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A request for an employee to be granted a <see cref="ClinicalPrivilege"/> (spec §11.3), running through a
/// 5-stage governance chain (<see cref="PrivilegeApprovalStage"/>: Credential Review → Department Head →
/// Medical Director → Credentials Committee → Medical Executive Committee) -- routed through the shared
/// workflow platform's "hr-privilege-approval" definition (Credentialing Officer role, then the employee's
/// own department head via org data, then Medical Director / Credentials Committee Chair / Medical Executive
/// Committee Chair roles in turn) when it can resolve every stage's assignee, degrading to HR's own
/// Approve/Reject screens otherwise -- see
/// <c>Features/Workflow/Integration/HrPrivilege/StartPrivilegeApprovalWorkflowHandler</c>. Approval at the
/// final stage creates the employee's actual <see cref="PrivilegeHistory"/> grant record.
/// </summary>
public sealed class PrivilegeRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid ClinicalPrivilegeId { get; private set; }

    public PrivilegeType PrivilegeType { get; private set; }

    public string Justification { get; private set; } = null!;

    public string? SupportingEvidence { get; private set; }

    public PrivilegeRequestStatus Status { get; private set; }

    public PrivilegeApprovalStage? CurrentApprovalStage { get; private set; }

    private PrivilegeRequest()
    {
    }

    public static PrivilegeRequest Create(Guid employeeId, Guid clinicalPrivilegeId, PrivilegeType privilegeType, string justification, string? supportingEvidence)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (clinicalPrivilegeId == Guid.Empty)
            throw new ArgumentException("Clinical privilege is required.", nameof(clinicalPrivilegeId));

        if (string.IsNullOrWhiteSpace(justification))
            throw new ArgumentException("Justification is required.", nameof(justification));

        return new PrivilegeRequest
        {
            EmployeeId = employeeId,
            ClinicalPrivilegeId = clinicalPrivilegeId,
            PrivilegeType = privilegeType,
            Justification = justification.Trim(),
            SupportingEvidence = string.IsNullOrWhiteSpace(supportingEvidence) ? null : supportingEvidence.Trim(),
            Status = PrivilegeRequestStatus.Draft
        };
    }

    public void SubmitForApproval()
    {
        if (Status != PrivilegeRequestStatus.Draft)
            throw new InvalidOperationException("Only a draft request can be submitted for approval.");

        AddDomainEvent(new Events.PrivilegeRequestSubmittedForApprovalDomainEvent(Id, EmployeeId));

        Status = PrivilegeRequestStatus.PendingApproval;
        CurrentApprovalStage = PrivilegeApprovalStage.CredentialReview;
    }

    /// <summary>Advances to the next governance stage, or to <see cref="PrivilegeRequestStatus.Approved"/> once the Medical Executive Committee stage clears.</summary>
    public void AdvanceApproval()
    {
        if (Status != PrivilegeRequestStatus.PendingApproval || CurrentApprovalStage is null)
            throw new InvalidOperationException("This request is not awaiting approval.");

        if (CurrentApprovalStage == PrivilegeApprovalStage.MedicalExecutiveCommittee)
        {
            Status = PrivilegeRequestStatus.Approved;
            CurrentApprovalStage = null;
        }
        else
        {
            CurrentApprovalStage += 1;
        }
    }

    public void Reject()
    {
        if (Status != PrivilegeRequestStatus.PendingApproval)
            throw new InvalidOperationException("Only a request pending approval can be rejected.");

        Status = PrivilegeRequestStatus.Rejected;
        CurrentApprovalStage = null;
    }

    public void Withdraw()
    {
        if (Status is not (PrivilegeRequestStatus.Draft or PrivilegeRequestStatus.PendingApproval))
            throw new InvalidOperationException("Only a draft or pending request can be withdrawn.");

        Status = PrivilegeRequestStatus.Withdrawn;
        CurrentApprovalStage = null;
    }
}
