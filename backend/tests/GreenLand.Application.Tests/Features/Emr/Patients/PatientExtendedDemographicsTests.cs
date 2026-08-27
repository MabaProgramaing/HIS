using GreenLand.Application.Features.Emr.Patients.Commands.SetPatientStatus;
using GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientExtendedDemographics;
using GreenLand.Application.Features.Emr.Patients.Queries.FindDuplicateCandidates;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class PatientExtendedDemographicsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public PatientExtendedDemographicsTests()
    {
        ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();

        var patient = Patient.Create(
            PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female,
            phoneNumber: "0791234567", nationalId: "9901012345");
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid ItemOf(string catalogCode)
        => _fixture.DbContext.ClinicalCatalogItems
            .First(i => _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == catalogCode)).Id;

    [Fact]
    public async Task UpdateExtendedDemographics_ResolvesCodedSnapshots()
    {
        var maritalItem = ItemOf("marital-status");
        var nationalityItem = ItemOf("nationality");
        var relationItem = ItemOf("relationship");

        var handler = new UpdatePatientExtendedDemographicsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(new UpdatePatientExtendedDemographicsCommand(
            _patientId, "P1234567", null, "أمينة حداد",
            maritalItem, nationalityItem, null, null, null,
            "0787654321", "Jordan",
            "Omar Haddad", relationItem, null, "0790000000",
            null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var patient = await _fixture.DbContext.Patients.FindAsync(_patientId);
        Assert.Equal("P1234567", patient!.PassportNumber);
        Assert.Equal("أمينة حداد", patient.ArabicName);
        Assert.Equal(maritalItem, patient.MaritalStatusItemId);
        Assert.False(string.IsNullOrWhiteSpace(patient.MaritalStatus));
        Assert.False(string.IsNullOrWhiteSpace(patient.Nationality));
        Assert.Equal("Omar Haddad", patient.EmergencyContactName);
        Assert.False(string.IsNullOrWhiteSpace(patient.EmergencyContactRelation));
    }

    [Fact]
    public async Task MarkDeceased_DeactivatesPatient_AndIsOneWay()
    {
        var handler = new MarkPatientDeceasedCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(
            new MarkPatientDeceasedCommand(_patientId, DateTimeOffset.UtcNow), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var patient = await _fixture.DbContext.Patients.FindAsync(_patientId);
        Assert.True(patient!.IsDeceased);
        Assert.False(patient.IsActive);

        var second = await handler.Handle(
            new MarkPatientDeceasedCommand(_patientId, DateTimeOffset.UtcNow), CancellationToken.None);
        Assert.True(second.IsFailure);
    }

    [Fact]
    public async Task FindDuplicates_ScoresPhonePlusNameDobMatch()
    {
        // NationalId is DB-unique so a same-id duplicate cannot exist; the realistic duplicate is
        // a re-registration with the same name/DOB/phone and no national id.
        var duplicate = Patient.Create(
            PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female,
            phoneNumber: "0791234567");
        var unrelated = Patient.Create(
            PersonName.Create("Layla", "Salem"), new DateOnly(1985, 5, 5), BiologicalSex.Female);
        _fixture.DbContext.Patients.AddRange(duplicate, unrelated);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new FindDuplicateCandidatesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateCandidatesQuery(_patientId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var top = Assert.Single(result.Value, c => c.PatientId == duplicate.Id);
        Assert.Equal(1.0m, top.Score);
        Assert.Contains("Phone", top.MatchedOn);
        Assert.Contains("Name+DateOfBirth", top.MatchedOn);
        Assert.DoesNotContain(result.Value, c => c.PatientId == unrelated.Id);
    }

    [Fact]
    public async Task FindDuplicates_PreRegistrationProbe_MatchesNameAndDob()
    {
        var handler = new FindDuplicateCandidatesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateCandidatesQuery(
            null, FirstName: "Amina", LastName: "Haddad", DateOfBirth: new DateOnly(1990, 1, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value);
        Assert.Equal(_patientId, candidate.PatientId);
        Assert.Contains("Name+DateOfBirth", candidate.MatchedOn);
    }

    public void Dispose() => _fixture.Dispose();
}
