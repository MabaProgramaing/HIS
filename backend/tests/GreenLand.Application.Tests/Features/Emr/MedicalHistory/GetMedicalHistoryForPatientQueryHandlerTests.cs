using GreenLand.Application.Features.Emr.MedicalHistory.Queries.GetMedicalHistoryForPatient;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicalHistory;

public class GetMedicalHistoryForPatientQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public GetMedicalHistoryForPatientQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        _fixture.DbContext.PastMedicalHistoryEntries.Add(PastMedicalHistoryEntry.Create(_patientId, "Hypertension"));
        _fixture.DbContext.FamilyHistoryEntries.Add(FamilyHistoryEntry.Create(_patientId, "Mother", "Diabetes"));
        _fixture.DbContext.SocialHistoryEntries.Add(
            SocialHistoryEntry.Create(_patientId, SocialHistoryCategory.Smoking, "Former smoker, quit 2020", DateTimeOffset.UtcNow));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsAllThreeHistorySections()
    {
        var handler = new GetMedicalHistoryForPatientQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetMedicalHistoryForPatientQuery(_patientId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.PastMedicalHistory);
        Assert.Single(result.Value.FamilyHistory);
        Assert.Single(result.Value.SocialHistory);
        Assert.Equal("Hypertension", result.Value.PastMedicalHistory[0].Condition);
        Assert.Equal("Mother", result.Value.FamilyHistory[0].Relationship);
    }

    [Fact]
    public async Task Handle_ForPatientWithNoHistory_ReturnsEmptyLists()
    {
        var otherPatientId = Guid.NewGuid();
        var handler = new GetMedicalHistoryForPatientQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetMedicalHistoryForPatientQuery(otherPatientId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.PastMedicalHistory);
        Assert.Empty(result.Value.FamilyHistory);
        Assert.Empty(result.Value.SocialHistory);
    }

    public void Dispose() => _fixture.Dispose();
}
