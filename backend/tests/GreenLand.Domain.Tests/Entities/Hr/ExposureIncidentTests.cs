using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ExposureIncidentTests
{
    private static readonly DateTimeOffset IncidentDateTime = new(2026, 2, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_Valid_StartsReported()
    {
        var incident = CreateValidIncident();

        Assert.Equal(ExposureIncidentStatus.Reported, incident.Status);
    }

    [Fact]
    public void RecordAssessment_ProphylaxisGivenWithoutDetails_Throws()
    {
        var incident = CreateValidIncident();

        Assert.Throws<ArgumentException>(() => incident.RecordAssessment(null, true, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordAssessment_Valid_MovesToUnderManagement()
    {
        var incident = CreateValidIncident();

        incident.RecordAssessment("Initial risk assessment done", true, "PEP started within 2 hours", DateTimeOffset.UtcNow);

        Assert.Equal(ExposureIncidentStatus.UnderManagement, incident.Status);
        Assert.True(incident.ProphylaxisGiven);
    }

    [Fact]
    public void RecordAssessment_WhenAlreadyAssessed_Throws()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ApplyWorkRestriction_BeforeAssessment_Throws()
    {
        var incident = CreateValidIncident();

        Assert.Throws<InvalidOperationException>(() =>
            incident.ApplyWorkRestriction("No patient contact", DateOnly.FromDateTime(IncidentDateTime.Date).AddDays(1), null));
    }

    [Fact]
    public void ApplyWorkRestriction_AfterAssessment_SetsRestriction()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);

        var start = DateOnly.FromDateTime(IncidentDateTime.Date).AddDays(1);
        incident.ApplyWorkRestriction("No patient contact", start, start.AddDays(6));

        Assert.True(incident.WorkRestrictionApplied);
    }

    [Fact]
    public void LiftWorkRestriction_WhenNotApplied_Throws()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => incident.LiftWorkRestriction());
    }

    [Fact]
    public void ClearForDuty_BeforeAssessment_Throws()
    {
        var incident = CreateValidIncident();

        Assert.Throws<InvalidOperationException>(() => incident.ClearForDuty("Occ Health MD", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithoutClearance_Throws()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => incident.Close(null, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WithPendingFollowUpTests_Throws()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);
        incident.ClearForDuty("Occ Health MD", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => incident.Close(null, true, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WhenClearedAndNoPendingTests_MovesToClosed()
    {
        var incident = CreateValidIncident();
        incident.RecordAssessment(null, false, null, DateTimeOffset.UtcNow);
        incident.ClearForDuty("Occ Health MD", DateTimeOffset.UtcNow);

        incident.Close("Case fully resolved", false, DateTimeOffset.UtcNow);

        Assert.Equal(ExposureIncidentStatus.Closed, incident.Status);
    }

    private static ExposureIncident CreateValidIncident() => ExposureIncident.Create(
        Guid.NewGuid(), ExposureType.NeedlestickInjury, IncidentDateTime, "Needlestick during phlebotomy",
        "Patient in bed 4", "Washed wound, reported to supervisor", "Charge Nurse");
}
