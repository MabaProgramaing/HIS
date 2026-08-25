using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class DisciplinaryCaseTests
{
    private static readonly DateOnly IncidentDate = new(2026, 1, 10);
    private static readonly DateOnly HearingDate = new(2026, 1, 13);
    private static readonly DateOnly DecisionDate = new(2026, 1, 20);

    [Fact]
    public void Create_Valid_StartsReported()
    {
        var @case = CreateValidCase();

        Assert.Equal(DisciplinaryCaseStatus.Reported, @case.Status);
    }

    [Fact]
    public void Create_WithEmptyDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DisciplinaryCase.Create(Guid.NewGuid(), "Manager", IncidentDate, "  ", DisciplinarySeverity.Minor));
    }

    [Fact]
    public void StartInvestigation_FromReported_MovesToUnderInvestigation()
    {
        var @case = CreateValidCase();

        @case.StartInvestigation(Guid.NewGuid());

        Assert.Equal(DisciplinaryCaseStatus.UnderInvestigation, @case.Status);
    }

    [Fact]
    public void StartInvestigation_WhenNotReported_Throws()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => @case.StartInvestigation(Guid.NewGuid()));
    }

    [Fact]
    public void ScheduleHearing_BeforeInvestigation_Throws()
    {
        var @case = CreateValidCase();

        Assert.Throws<InvalidOperationException>(() => @case.ScheduleHearing(HearingDate, null));
    }

    [Fact]
    public void ScheduleHearing_AfterInvestigation_MovesToHearingScheduled()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());

        @case.ScheduleHearing(HearingDate, "Room 2");

        Assert.Equal(DisciplinaryCaseStatus.HearingScheduled, @case.Status);
    }

    [Fact]
    public void RecordDecision_BeforeHearingScheduled_Throws()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => @case.RecordDecision("Written warning", DecisionDate));
    }

    [Fact]
    public void RecordDecision_AfterHearingScheduled_MovesToDecisionMade()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());
        @case.ScheduleHearing(HearingDate, null);

        @case.RecordDecision("Written warning issued", DecisionDate);

        Assert.Equal(DisciplinaryCaseStatus.DecisionMade, @case.Status);
    }

    [Fact]
    public void RecordDecision_WithEmptySummary_Throws()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());
        @case.ScheduleHearing(HearingDate, null);

        Assert.Throws<ArgumentException>(() => @case.RecordDecision(" ", DecisionDate));
    }

    [Fact]
    public void Close_BeforeDecisionMade_Throws()
    {
        var @case = CreateValidCase();

        Assert.Throws<InvalidOperationException>(() => @case.Close(null, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithOpenActions_Throws()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());
        @case.ScheduleHearing(HearingDate, null);
        @case.RecordDecision("Written warning", DecisionDate);

        Assert.Throws<InvalidOperationException>(() => @case.Close(null, true, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithNoOpenActions_MovesToClosed()
    {
        var @case = CreateValidCase();
        @case.StartInvestigation(Guid.NewGuid());
        @case.ScheduleHearing(HearingDate, null);
        @case.RecordDecision("Written warning", DecisionDate);

        @case.Close("All actions finalized", false, DateTimeOffset.UtcNow);

        Assert.Equal(DisciplinaryCaseStatus.Closed, @case.Status);
    }

    private static DisciplinaryCase CreateValidCase() =>
        DisciplinaryCase.Create(Guid.NewGuid(), "Ward Manager", IncidentDate, "Repeated tardiness", DisciplinarySeverity.Minor);
}
