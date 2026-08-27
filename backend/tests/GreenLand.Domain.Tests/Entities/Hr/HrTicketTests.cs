using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class HrTicketTests
{
    private static readonly DateOnly DueBy = new(2026, 2, 1);

    [Fact]
    public void Create_Valid_StartsOpen()
    {
        var ticket = CreateValidTicket();

        Assert.Equal(TicketStatus.Open, ticket.Status);
    }

    [Fact]
    public void Create_WithEmptySubject_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            HrTicket.Create("TCK-000001", Guid.NewGuid(), TicketCategory.Leave, TicketPriority.Normal, " ", "Description", DueBy));
    }

    [Fact]
    public void AssignAgent_FromOpen_MovesToAssigned()
    {
        var ticket = CreateValidTicket();

        ticket.AssignAgent(Guid.NewGuid());

        Assert.Equal(TicketStatus.Assigned, ticket.Status);
    }

    [Fact]
    public void AssignAgent_WhenResolved_Throws()
    {
        var ticket = CreateValidTicket();
        ticket.AssignAgent(Guid.NewGuid());
        ticket.StartProgress();
        ticket.Resolve("Fixed", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => ticket.AssignAgent(Guid.NewGuid()));
    }

    [Fact]
    public void StartProgress_BeforeAssigned_Throws()
    {
        var ticket = CreateValidTicket();

        Assert.Throws<InvalidOperationException>(() => ticket.StartProgress());
    }

    [Fact]
    public void StartProgress_AfterAssigned_MovesToInProgress()
    {
        var ticket = CreateValidTicket();
        ticket.AssignAgent(Guid.NewGuid());

        ticket.StartProgress();

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
    }

    [Fact]
    public void Escalate_WithEmptyReason_Throws()
    {
        var ticket = CreateValidTicket();

        Assert.Throws<ArgumentException>(() => ticket.Escalate(" "));
    }

    [Fact]
    public void Escalate_WhenOpen_MovesToEscalated()
    {
        var ticket = CreateValidTicket();

        ticket.Escalate("SLA breach imminent");

        Assert.Equal(TicketStatus.Escalated, ticket.Status);
    }

    [Fact]
    public void Escalate_WhenClosed_Throws()
    {
        var ticket = CreateValidTicket();
        ticket.AssignAgent(Guid.NewGuid());
        ticket.StartProgress();
        ticket.Resolve("Fixed", DateTimeOffset.UtcNow);
        ticket.Close(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => ticket.Escalate("Too late"));
    }

    [Fact]
    public void Resolve_BeforeAssigned_Throws()
    {
        var ticket = CreateValidTicket();

        Assert.Throws<InvalidOperationException>(() => ticket.Resolve("Fixed", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Resolve_FromEscalated_MovesToResolved()
    {
        var ticket = CreateValidTicket();
        ticket.AssignAgent(Guid.NewGuid());
        ticket.Escalate("Needs attention");

        ticket.Resolve("Resolved after escalation", DateTimeOffset.UtcNow);

        Assert.Equal(TicketStatus.Resolved, ticket.Status);
    }

    [Fact]
    public void Close_BeforeResolved_Throws()
    {
        var ticket = CreateValidTicket();

        Assert.Throws<InvalidOperationException>(() => ticket.Close(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_AfterResolved_MovesToClosed()
    {
        var ticket = CreateValidTicket();
        ticket.AssignAgent(Guid.NewGuid());
        ticket.StartProgress();
        ticket.Resolve("Fixed", DateTimeOffset.UtcNow);

        ticket.Close(DateTimeOffset.UtcNow);

        Assert.Equal(TicketStatus.Closed, ticket.Status);
    }

    private static HrTicket CreateValidTicket() =>
        HrTicket.Create("TCK-000001", Guid.NewGuid(), TicketCategory.Leave, TicketPriority.Normal, "Leave balance question", "Description", DueBy);
}
