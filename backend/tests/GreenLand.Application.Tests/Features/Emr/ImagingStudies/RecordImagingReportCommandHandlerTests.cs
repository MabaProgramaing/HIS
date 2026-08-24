using GreenLand.Application.Features.Emr.ImagingStudies.Commands.RecordImagingReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ImagingStudies;

public class RecordImagingReportCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _studyId;
    private readonly Guid _radiologistId;

    public RecordImagingReportCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var radiologist = AppUser.Create("dr.sara", "hash", PersonName.Create("Sara", "Khoury"), ContactInfo.Create("sara@example.com"));
        _fixture.DbContext.AppUsers.Add(radiologist);
        _radiologistId = radiologist.Id;

        var study = ImagingStudy.Create(patient.Id, ImagingModality.XRay, "Chest", Laterality.NotApplicable, provider.Id, "Cough");
        _fixture.DbContext.ImagingStudies.Add(study);
        _studyId = study.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsReport()
    {
        var currentUser = new FakeCurrentUserService { UserId = _radiologistId };
        var handler = new RecordImagingReportCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecordImagingReportCommand(_studyId, "No acute findings.", "Normal", null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var study = await _fixture.DbContext.ImagingStudies.FindAsync(_studyId);
        Assert.Equal(ImagingStudyStatus.Reported, study!.Status);
        Assert.Equal(_radiologistId, study.RadiologistId);
    }

    [Fact]
    public async Task Handle_WithUnknownStudy_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _radiologistId };
        var handler = new RecordImagingReportCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecordImagingReportCommand(Guid.NewGuid(), "Report", null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ImagingStudy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
