using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An HR service desk ticket (spec §92): Open -> Assigned -> InProgress -> Resolved -> Closed, with an
/// Escalated side-state reachable from any open state. <see cref="TicketNumber"/> is computed by the
/// handler (this codebase has no sequence-generator infrastructure -- every other module's "number"
/// field, e.g. Requisition/Contract/PayrollRun, is likewise assigned outside the entity) and passed
/// into <see cref="Create"/> already formed. <see cref="DueBy"/> is a transparent, documented SLA rule
/// computed once at creation from priority+category -- see <c>CreateHrTicketCommandHandler</c>.
/// File attachments are explicitly out of scope: no generic blob-storage/attachment infrastructure
/// exists yet in this codebase to point tickets at honestly.
/// </summary>
public sealed class HrTicket : AuditableEntity
{
    public string TicketNumber { get; private set; } = null!;

    public Guid EmployeeId { get; private set; }

    public TicketCategory Category { get; private set; }

    public TicketPriority Priority { get; private set; }

    public string Subject { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    public DateOnly DueBy { get; private set; }

    public Guid? AssignedAgentEmployeeId { get; private set; }

    public TicketStatus Status { get; private set; }

    public string? EscalationReason { get; private set; }

    public string? ResolutionNotes { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private HrTicket()
    {
    }

    public static HrTicket Create(
        string ticketNumber, Guid employeeId, TicketCategory category, TicketPriority priority,
        string subject, string description, DateOnly dueBy)
    {
        if (string.IsNullOrWhiteSpace(ticketNumber))
            throw new ArgumentException("Ticket number is required.", nameof(ticketNumber));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject is required.", nameof(subject));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new HrTicket
        {
            TicketNumber = ticketNumber.Trim().ToUpperInvariant(),
            EmployeeId = employeeId,
            Category = category,
            Priority = priority,
            Subject = subject.Trim(),
            Description = description.Trim(),
            DueBy = dueBy,
            Status = TicketStatus.Open
        };
    }

    public void AssignAgent(Guid agentEmployeeId)
    {
        if (Status is TicketStatus.Resolved or TicketStatus.Closed)
            throw new InvalidOperationException("Cannot assign an agent to a resolved or closed ticket.");

        if (agentEmployeeId == Guid.Empty)
            throw new ArgumentException("Agent is required.", nameof(agentEmployeeId));

        AssignedAgentEmployeeId = agentEmployeeId;
        Status = TicketStatus.Assigned;
    }

    public void StartProgress()
    {
        if (Status != TicketStatus.Assigned)
            throw new InvalidOperationException("Only an assigned ticket can move into progress.");

        Status = TicketStatus.InProgress;
    }

    public void Escalate(string reason)
    {
        if (Status is TicketStatus.Resolved or TicketStatus.Closed)
            throw new InvalidOperationException("Cannot escalate a resolved or closed ticket.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("An escalation reason is required.", nameof(reason));

        EscalationReason = reason.Trim();
        Status = TicketStatus.Escalated;
    }

    public void Resolve(string resolutionNotes, DateTimeOffset resolvedAt)
    {
        if (Status is not (TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Escalated))
            throw new InvalidOperationException("Only an assigned, in-progress, or escalated ticket can be resolved.");

        if (string.IsNullOrWhiteSpace(resolutionNotes))
            throw new ArgumentException("Resolution notes are required.", nameof(resolutionNotes));

        ResolutionNotes = resolutionNotes.Trim();
        ResolvedAt = resolvedAt;
        Status = TicketStatus.Resolved;
    }

    public void Close(DateTimeOffset closedAt)
    {
        if (Status != TicketStatus.Resolved)
            throw new InvalidOperationException("Only a resolved ticket can be closed.");

        ClosedAt = closedAt;
        Status = TicketStatus.Closed;
    }
}
