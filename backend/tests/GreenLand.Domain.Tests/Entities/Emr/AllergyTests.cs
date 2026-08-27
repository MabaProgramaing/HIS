using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class AllergyTests
{
    [Fact]
    public void Create_SetsStatusActive_AndRaisesDomainEvent()
    {
        var allergy = Allergy.Create(
            Guid.NewGuid(),
            AllergyCategory.Medication,
            "Penicillin",
            "Hives and swelling",
            AllergySeverity.Severe,
            AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        Assert.Equal(AllergyStatus.Active, allergy.Status);
        Assert.Single(allergy.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyAllergen_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Allergy.Create(
                Guid.NewGuid(),
                AllergyCategory.Food,
                "",
                "Rash",
                AllergySeverity.Mild,
                AllergyCriticality.Low,
                AllergyVerificationStatus.Unconfirmed,
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithoutRecorder_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Allergy.Create(
                Guid.NewGuid(),
                AllergyCategory.Food,
                "Peanuts",
                "Anaphylaxis",
                AllergySeverity.LifeThreatening,
                AllergyCriticality.High,
                AllergyVerificationStatus.Confirmed,
                Guid.Empty,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void UpdateClinicalDetails_UpdatesFields()
    {
        var allergy = Allergy.Create(
            Guid.NewGuid(),
            AllergyCategory.Environmental,
            "Pollen",
            "Sneezing",
            AllergySeverity.Mild,
            AllergyCriticality.Low,
            AllergyVerificationStatus.Unconfirmed,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        allergy.UpdateClinicalDetails("Sneezing and watery eyes", AllergySeverity.Moderate, AllergyCriticality.UnableToAssess, AllergyVerificationStatus.Confirmed, "Seasonal");

        Assert.Equal("Sneezing and watery eyes", allergy.ReactionDescription);
        Assert.Equal(AllergySeverity.Moderate, allergy.Severity);
        Assert.Equal(AllergyCriticality.UnableToAssess, allergy.Criticality);
        Assert.Equal(AllergyVerificationStatus.Confirmed, allergy.VerificationStatus);
        Assert.Equal("Seasonal", allergy.Notes);
    }

    [Fact]
    public void ChangeStatus_RaisesDomainEvent()
    {
        var allergy = Allergy.Create(
            Guid.NewGuid(),
            AllergyCategory.Medication,
            "Sulfa drugs",
            "Rash",
            AllergySeverity.Moderate,
            AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        allergy.ChangeStatus(AllergyStatus.Resolved);

        Assert.Equal(AllergyStatus.Resolved, allergy.Status);
        Assert.Equal(2, allergy.DomainEvents.Count);
    }
}
