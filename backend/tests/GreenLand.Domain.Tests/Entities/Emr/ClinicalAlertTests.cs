using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalAlertTests
{
    private static ClinicalAlert CreateAlert() =>
        ClinicalAlert.Create(
            Guid.NewGuid(), ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
            "Patient has an active allergy to Penicillin", "AllergyWarningRule", 1,
            recommendation: "Verify with prescriber before administering");

    [Fact]
    public void Create_SetsStatusActive_AndRaisesDomainEvent()
    {
        var alert = CreateAlert();

        Assert.Equal(ClinicalAlertStatus.Active, alert.Status);
        Assert.Single(alert.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyMessage_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalAlert.Create(
                Guid.NewGuid(), ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
                " ", "AllergyWarningRule", 1));
    }

    [Fact]
    public void Create_WithEmptySource_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalAlert.Create(
                Guid.NewGuid(), ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
                "Message", " ", 1));
    }

    [Fact]
    public void Create_WithEmptyPatientId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalAlert.Create(
                Guid.Empty, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
                "Message", "AllergyWarningRule", 1));
    }

    [Fact]
    public void Acknowledge_SetsStatusAndActor_AndRaisesDomainEvent()
    {
        var alert = CreateAlert();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        alert.Acknowledge(userId, now);

        Assert.Equal(ClinicalAlertStatus.Acknowledged, alert.Status);
        Assert.Equal(userId, alert.AcknowledgedBy);
        Assert.Equal(now, alert.AcknowledgedAt);
        Assert.Equal(2, alert.DomainEvents.Count);
    }

    [Fact]
    public void Acknowledge_AfterAlreadyAcknowledged_ThrowsInvalidOperation()
    {
        var alert = CreateAlert();
        alert.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => alert.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Override_SetsStatusActorAndReason_AndRaisesDomainEvent()
    {
        var alert = CreateAlert();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        alert.Override(userId, now, "Prescriber confirmed patient tolerates this medication");

        Assert.Equal(ClinicalAlertStatus.Overridden, alert.Status);
        Assert.Equal(userId, alert.OverriddenBy);
        Assert.Equal(now, alert.OverriddenAt);
        Assert.Equal("Prescriber confirmed patient tolerates this medication", alert.OverrideReason);
        Assert.Equal(2, alert.DomainEvents.Count);
    }

    [Fact]
    public void Override_WithEmptyReason_Throws()
    {
        var alert = CreateAlert();

        Assert.Throws<ArgumentException>(() => alert.Override(Guid.NewGuid(), DateTimeOffset.UtcNow, " "));
    }

    [Fact]
    public void Override_AfterAlreadyAcknowledged_ThrowsInvalidOperation()
    {
        var alert = CreateAlert();
        alert.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => alert.Override(Guid.NewGuid(), DateTimeOffset.UtcNow, "Reason"));
    }
}
