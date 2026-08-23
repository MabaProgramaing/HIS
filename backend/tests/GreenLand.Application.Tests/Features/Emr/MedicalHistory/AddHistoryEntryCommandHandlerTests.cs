using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;
using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddPastMedicalHistoryEntry;
using GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddSocialHistoryEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicalHistory;

public class AddHistoryEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public AddHistoryEntryCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task AddPastMedical_WithValidRequest_Succeeds()
    {
        var handler = new AddPastMedicalHistoryEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddPastMedicalHistoryEntryCommand(_patientId, "Hypertension", null, null, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(await _fixture.DbContext.PastMedicalHistoryEntries.FindAsync(result.Value));
    }

    [Fact]
    public async Task AddPastMedical_WithUnknownPatient_FailsNotFound()
    {
        var handler = new AddPastMedicalHistoryEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddPastMedicalHistoryEntryCommand(Guid.NewGuid(), "Hypertension", null, null, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task AddFamily_WithValidRequest_Succeeds()
    {
        var handler = new AddFamilyHistoryEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddFamilyHistoryEntryCommand(_patientId, "Mother", "Diabetes", null, null, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(await _fixture.DbContext.FamilyHistoryEntries.FindAsync(result.Value));
    }

    [Fact]
    public async Task AddSocial_WithValidRequest_Succeeds()
    {
        var handler = new AddSocialHistoryEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new AddSocialHistoryEntryCommand(_patientId, SocialHistoryCategory.Smoking, "Former smoker"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(await _fixture.DbContext.SocialHistoryEntries.FindAsync(result.Value));
    }

    public void Dispose() => _fixture.Dispose();
}
