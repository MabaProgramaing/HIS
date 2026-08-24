using System.Text;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.UploadDocument;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.VerifyDocument;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalDocuments;

public class UploadDocumentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeFileStorageService _fileStorage = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _providerId;

    public UploadDocumentCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _providerId = provider.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UploadDocumentCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fileStorage, new FakeCurrentUserService { UserId = _providerId }, new FakeDateTimeProvider());

    private static MemoryStream CreateContentStream(string text = "sample document content") => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task Handle_WithValidRequest_UploadsDocumentAndComputesChecksum()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new UploadDocumentCommand(
                _patientId, CreateContentStream(), "old-report.pdf", "application/pdf", 24, ClinicalDocumentType.ScannedPaperRecord,
                _encounterId, null, null, null, null, "Old external report", DocumentConfidentialityLevel.Normal, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var document = await _fixture.DbContext.ClinicalDocuments.FindAsync(result.Value);
        Assert.NotNull(document);
        Assert.Equal("old-report.pdf", document!.FileName);
        Assert.Equal("Fake", document.StorageProvider);
        Assert.False(string.IsNullOrWhiteSpace(document.StorageKey));
        Assert.False(string.IsNullOrWhiteSpace(document.Checksum));
        Assert.Equal(DocumentVerificationStatus.Unverified, document.VerificationStatus);
    }

    [Fact]
    public async Task Handle_StoresRetrievableContentMatchingWhatWasUploaded()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new UploadDocumentCommand(
                _patientId, CreateContentStream("hello clinical document"), "note.pdf", "application/pdf", 24, ClinicalDocumentType.Other,
                null, null, null, null, null, null, DocumentConfidentialityLevel.Normal, null, null, null),
            CancellationToken.None);

        var document = await _fixture.DbContext.ClinicalDocuments.FindAsync(result.Value);
        await using var stored = await _fileStorage.OpenReadAsync(document!.StorageKey);
        using var reader = new StreamReader(stored);

        Assert.Equal("hello clinical document", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task Handle_WithUnknownEncounter_FailsValidation()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new UploadDocumentCommand(
                _patientId, CreateContentStream(), "report.pdf", "application/pdf", 24, ClinicalDocumentType.Other,
                Guid.NewGuid(), null, null, null, null, null, DocumentConfidentialityLevel.Normal, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalDocument.InvalidEncounter", result.FirstError.Code);
    }

    [Fact]
    public async Task Verify_ThenVerifyAgain_FailsConflict()
    {
        var handler = CreateHandler();

        var uploadResult = await handler.Handle(
            new UploadDocumentCommand(
                _patientId, CreateContentStream(), "report.pdf", "application/pdf", 24, ClinicalDocumentType.Other,
                null, null, null, null, null, null, DocumentConfidentialityLevel.Normal, null, null, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var verifyHandler = new VerifyDocumentCommandHandler(
            _fixture.UnitOfWork, new FakeCurrentUserService { UserId = _providerId }, new FakeDateTimeProvider());

        var firstVerify = await verifyHandler.Handle(new VerifyDocumentCommand(uploadResult.Value), CancellationToken.None);
        Assert.True(firstVerify.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var secondVerify = await verifyHandler.Handle(new VerifyDocumentCommand(uploadResult.Value), CancellationToken.None);
        Assert.True(secondVerify.IsFailure);
        Assert.Equal("ClinicalDocument.InvalidStatus", secondVerify.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
