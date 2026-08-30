namespace GreenLand.Domain.Entities.Hr;

/// <summary>Stored as a string (see <c>EmployeeConfiguration</c>), so member order/numeric value is
/// display-only and never affects persisted data -- new members can be appended freely.</summary>
public enum EmploymentStatus
{
    Active = 1,
    OnLeave = 2,
    Suspended = 3,
    Terminated = 4,

    /// <summary>Hired with a future <see cref="Employee.HireDate"/> -- not yet a live employee.
    /// Set by <see cref="Employee.MarkAsPreHire"/>; cleared by <see cref="Employee.ActivateFromPreHire"/>
    /// once the hire date arrives and the mandatory-onboarding gate clears.</summary>
    PreHire = 5,

    /// <summary>Temporarily assigned to another entity/location (spec: a real HR classification, not a
    /// termination). Set/cleared automatically by <c>TransferEmployeeCommandHandler</c> based on the
    /// transfer's <see cref="AssignmentChangeType"/> being (or no longer being) <see cref="AssignmentChangeType.Secondment"/>.</summary>
    Seconded = 6,

    /// <summary>Resignation/termination notice has been given and is being worked out. Set automatically
    /// by <c>CreateOffboardingCaseCommandHandler</c> when an offboarding case opens.</summary>
    NoticePeriod = 7,

    /// <summary>Left through retirement specifically -- set automatically by
    /// <c>CloseOffboardingCaseCommandHandler</c> when the closing case's <see cref="TerminationReason"/>
    /// is <see cref="TerminationReason.Retirement"/>, instead of the generic <see cref="Terminated"/>.</summary>
    Retired = 8,

    /// <summary>Employee is deceased -- set automatically by <c>CloseOffboardingCaseCommandHandler</c>
    /// when the closing case's <see cref="TerminationReason"/> is <see cref="TerminationReason.Death"/>.</summary>
    Deceased = 9
}
