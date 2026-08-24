using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class PatientTests
{
    private static PersonName Name => PersonName.Create("Amina", "Haddad");

    [Fact]
    public void Create_GeneratesUniqueMrnDerivedFromId()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);

        Assert.StartsWith("MRN-", patient.Mrn);
        Assert.True(patient.IsActive);
    }

    [Fact]
    public void Create_TwoPatients_HaveDifferentMrns()
    {
        var first = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);
        var second = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);

        Assert.NotEqual(first.Mrn, second.Mrn);
    }

    [Fact]
    public void Create_WithFutureDateOfBirth_Throws()
    {
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        Assert.Throws<ArgumentException>(() => Patient.Create(Name, futureDate, BiologicalSex.Male));
    }

    [Fact]
    public void Create_RaisesPatientCreatedDomainEvent()
    {
        var patient = Patient.Create(Name, new DateOnly(1985, 5, 5), BiologicalSex.Male);

        Assert.Single(patient.DomainEvents);
    }

    [Fact]
    public void UpdateDemographics_ChangesFieldsButNotMrn()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);
        var originalMrn = patient.Mrn;

        patient.UpdateDemographics(
            PersonName.Create("Layla", "Haddad"),
            BiologicalSex.Female,
            "Female",
            BloodType.OPositive,
            "0100000000",
            "layla@example.com",
            "123 Main St",
            "Amman",
            "9988776655");

        Assert.Equal(originalMrn, patient.Mrn);
        Assert.Equal("Layla", patient.Name.FirstName);
        Assert.Equal(BloodType.OPositive, patient.BloodType);
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);

        patient.Deactivate();

        Assert.False(patient.IsActive);
    }

    [Fact]
    public void Create_DefaultsToNormalConfidentiality()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);

        Assert.Equal(PatientConfidentialityLevel.Normal, patient.ConfidentialityLevel);
    }

    [Fact]
    public void ClassifyConfidentiality_ToNewLevel_RaisesDomainEvent()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);
        patient.ClearDomainEvents();

        patient.ClassifyConfidentiality(PatientConfidentialityLevel.Restricted);

        Assert.Equal(PatientConfidentialityLevel.Restricted, patient.ConfidentialityLevel);
        Assert.Single(patient.DomainEvents);
    }

    [Fact]
    public void ClassifyConfidentiality_ToSameLevel_IsNoOp()
    {
        var patient = Patient.Create(Name, new DateOnly(1990, 1, 1), BiologicalSex.Female);
        patient.ClearDomainEvents();

        patient.ClassifyConfidentiality(PatientConfidentialityLevel.Normal);

        Assert.Empty(patient.DomainEvents);
    }
}
