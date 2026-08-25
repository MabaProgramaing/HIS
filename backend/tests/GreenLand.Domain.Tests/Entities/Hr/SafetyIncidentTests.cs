using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SafetyIncidentTests
{
    private static readonly DateTimeOffset IncidentDateTime = new(2026, 2, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_LinkedExposureIncident_WithWrongType_Throws()
    {
        Assert.Throws<ArgumentException>(() => SafetyIncident.Create(
            Guid.NewGuid(), null, Guid.NewGuid(), null, SafetyIncidentType.NearMiss, SafetyIncidentSeverity.Minor,
            IncidentDateTime, "Ward 3", "Spilled liquid on floor", Guid.NewGuid()));
    }

    [Fact]
    public void Create_ExposureIncidentType_WithLink_Succeeds()
    {
        var incident = SafetyIncident.Create(
            Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), SafetyIncidentType.ExposureIncident,
            SafetyIncidentSeverity.Serious, IncidentDateTime, "Ward 3", "Needlestick exposure", Guid.NewGuid());

        Assert.NotNull(incident.LinkedExposureIncidentId);
    }

    [Fact]
    public void Create_Valid_StartsReported()
    {
        var incident = CreateValidIncident();

        Assert.Equal(SafetyIncidentStatus.Reported, incident.Status);
    }

    [Fact]
    public void StartInvestigation_FromReported_MovesToUnderInvestigation()
    {
        var incident = CreateValidIncident();

        incident.StartInvestigation(Guid.NewGuid());

        Assert.Equal(SafetyIncidentStatus.UnderInvestigation, incident.Status);
    }

    [Fact]
    public void StartInvestigation_WhenAlreadyInvestigating_Throws()
    {
        var incident = CreateValidIncident();
        incident.StartInvestigation(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => incident.StartInvestigation(Guid.NewGuid()));
    }

    [Fact]
    public void RecordActionsTaken_BeforeInvestigation_Throws()
    {
        var incident = CreateValidIncident();

        Assert.Throws<InvalidOperationException>(() =>
            incident.RecordActionsTaken("Wet floor sign missing", "Placed warning signage", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordActionsTaken_AfterInvestigation_MovesToActionTaken()
    {
        var incident = CreateValidIncident();
        incident.StartInvestigation(Guid.NewGuid());

        incident.RecordActionsTaken("Wet floor sign missing", "Placed warning signage", "Weekly signage audit", DateTimeOffset.UtcNow);

        Assert.Equal(SafetyIncidentStatus.ActionTaken, incident.Status);
    }

    [Fact]
    public void RecordReturnToWork_WithoutInjuredEmployee_Throws()
    {
        var incident = CreateValidIncident();

        Assert.Throws<InvalidOperationException>(() => incident.RecordReturnToWork(new DateOnly(2026, 2, 10)));
    }

    [Fact]
    public void RecordReturnToWork_WithInjuredEmployee_Succeeds()
    {
        var incident = SafetyIncident.Create(
            Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), SafetyIncidentType.EmployeeInjury,
            SafetyIncidentSeverity.Moderate, IncidentDateTime, "Ward 3", "Slipped on wet floor", null);

        incident.RecordReturnToWork(new DateOnly(2026, 2, 10));

        Assert.Equal(new DateOnly(2026, 2, 10), incident.ReturnToWorkDate);
    }

    [Fact]
    public void Close_BeforeActionTaken_Throws()
    {
        var incident = CreateValidIncident();
        incident.StartInvestigation(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => incident.Close(null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_AfterActionTaken_MovesToClosed()
    {
        var incident = CreateValidIncident();
        incident.StartInvestigation(Guid.NewGuid());
        incident.RecordActionsTaken("Root cause", "Corrective action", null, DateTimeOffset.UtcNow);

        incident.Close("Verified fix in place", DateTimeOffset.UtcNow);

        Assert.Equal(SafetyIncidentStatus.Closed, incident.Status);
    }

    private static SafetyIncident CreateValidIncident() => SafetyIncident.Create(
        Guid.NewGuid(), null, Guid.NewGuid(), null, SafetyIncidentType.NearMiss, SafetyIncidentSeverity.Minor,
        IncidentDateTime, "Ward 3", "Spilled liquid on floor, no one hurt", null);
}
