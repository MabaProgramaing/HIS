using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

public sealed class InterviewPanelMember : AuditableEntity
{
    public Guid InterviewId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public bool IsLead { get; private set; }

    public bool ConflictOfInterestDeclared { get; private set; }

    public string? ConflictOfInterestNotes { get; private set; }

    private InterviewPanelMember()
    {
    }

    public static InterviewPanelMember Create(
        Guid interviewId, Guid employeeId, bool isLead, bool conflictOfInterestDeclared, string? conflictOfInterestNotes)
    {
        if (interviewId == Guid.Empty)
            throw new ArgumentException("Interview is required.", nameof(interviewId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new InterviewPanelMember
        {
            InterviewId = interviewId,
            EmployeeId = employeeId,
            IsLead = isLead,
            ConflictOfInterestDeclared = conflictOfInterestDeclared,
            ConflictOfInterestNotes = conflictOfInterestDeclared && !string.IsNullOrWhiteSpace(conflictOfInterestNotes)
                ? conflictOfInterestNotes.Trim()
                : null
        };
    }
}
