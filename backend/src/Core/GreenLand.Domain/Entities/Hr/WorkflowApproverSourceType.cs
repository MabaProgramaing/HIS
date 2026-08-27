namespace GreenLand.Domain.Entities.Hr;

/// <summary>Where a <see cref="WorkflowStepDefinition"/> resolves its eligible approver(s) from at runtime.</summary>
public enum WorkflowApproverSourceType
{
    /// <summary>Every employee whose linked AppUser holds the <see cref="WorkflowStepDefinition.ApproverRoleCode"/> role.</summary>
    Role = 1,

    /// <summary>Exactly one named employee, <see cref="WorkflowStepDefinition.ApproverUserId"/>.</summary>
    SpecificUser = 2,

    /// <summary>The requester's manager chain -- level 1 is the direct manager, level 2 the skip-level, etc.
    /// (see <see cref="WorkflowStepDefinition.ManagerHierarchyLevel"/>).</summary>
    ManagerHierarchy = 3,

    /// <summary>The employee occupying the top (no-internal-report-to) position within the requester's
    /// current org unit -- see <c>WorkflowRuntimeService.ResolveDepartmentHeadAsync</c> for the honest
    /// scope note on why this is derived rather than a dedicated "head" field (none exists on <c>OrgUnit</c> yet).</summary>
    DepartmentHead = 4
}
