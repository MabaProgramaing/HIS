using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ConsultationTests
{
    private static Consultation CreateConsultation() =>
        Consultation.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Infectious Disease",
            "Recommend antibiotic regimen for resistant organism", OrderPriority.Urgent, DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsStatusRequested_AndRaisesDomainEvent()
    {
        var consultation = CreateConsultation();

        Assert.Equal(ConsultationStatus.Requested, consultation.Status);
        Assert.Single(consultation.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyClinicalQuestion_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Consultation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Infectious Disease", "", OrderPriority.Urgent, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void FullForwardLifecycle_Succeeds()
    {
        var consultation = CreateConsultation();
        var consultantId = Guid.NewGuid();

        consultation.Accept(consultantId);
        Assert.Equal(ConsultationStatus.Accepted, consultation.Status);
        Assert.Equal(consultantId, consultation.ConsultantId);

        consultation.Complete("Switch to meropenem", "Reassess in 48 hours", "ID follow-up in 1 week", DateTimeOffset.UtcNow);
        Assert.Equal(ConsultationStatus.Completed, consultation.Status);
        Assert.Equal("Switch to meropenem", consultation.Response);
        Assert.Equal("Reassess in 48 hours", consultation.Recommendations);
        Assert.Equal("ID follow-up in 1 week", consultation.FollowUpInstructions);
        Assert.NotNull(consultation.RespondedAt);
    }

    [Fact]
    public void Complete_CanSkipAccepted_DirectlyFromRequested()
    {
        var consultation = CreateConsultation();

        consultation.Complete("Curbside answer, no formal consult needed", null, null, DateTimeOffset.UtcNow);

        Assert.Equal(ConsultationStatus.Completed, consultation.Status);
    }

    [Fact]
    public void Accept_WithEmptyConsultant_Throws()
    {
        var consultation = CreateConsultation();

        Assert.Throws<ArgumentException>(() => consultation.Accept(Guid.Empty));
    }

    [Fact]
    public void Complete_WithEmptyResponse_Throws()
    {
        var consultation = CreateConsultation();

        Assert.Throws<ArgumentException>(() => consultation.Complete(" ", null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Decline_AfterCompleted_ThrowsInvalidOperation()
    {
        var consultation = CreateConsultation();
        consultation.Complete("Answered", null, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => consultation.Decline("too late"));
    }
}
