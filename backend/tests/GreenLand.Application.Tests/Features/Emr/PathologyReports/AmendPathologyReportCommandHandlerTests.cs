using GreenLand.Application.Features.Emr.PathologyReports.Commands.AmendPathologyReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.PathologyReports;

public class AmendPathologyReportCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _finalReportId;
    private readonly Guid _preliminaryReportId;
    private readonly Guid _pathologistId;

    public AmendPathologyReportCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var pathologist = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Odeh"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(pathologist);
        _pathologistId = pathologist.Id;

        var finalReport = PathologyReport.Create(patient.Id, "Skin biopsy, left forearm");
        finalReport.Finalize(pathologist.Id, "Benign nevus", null, DateTimeOffset.UtcNow);
        _fixture.DbContext.PathologyReports.Add(finalReport);
        _finalReportId = finalReport.Id;

        var preliminaryReport = PathologyReport.Create(patient.Id, "Lymph node biopsy");
        _fixture.DbContext.PathologyReports.Add(preliminaryReport);
        _preliminaryReportId = preliminaryReport.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_OnFinalReport_CreatesAmendmentAndSetsStatusAmended()
    {
        var currentUser = new FakeCurrentUserService { UserId = _pathologistId };
        var handler = new AmendPathologyReportCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new AmendPathologyReportCommand(_finalReportId, "Margin status corrected to clear.", "Initial transcription error");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var report = await _fixture.DbContext.PathologyReports.FindAsync(_finalReportId);
        Assert.Equal(PathologyReportStatus.Amended, report!.Status);

        var amendment = await _fixture.DbContext.PathologyReportAmendments.FindAsync(result.Value);
        Assert.NotNull(amendment);
        Assert.Equal("Margin status corrected to clear.", amendment!.AmendedText);
    }

    [Fact]
    public async Task Handle_OnPreliminaryReport_FailsConflict()
    {
        var currentUser = new FakeCurrentUserService { UserId = _pathologistId };
        var handler = new AmendPathologyReportCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new AmendPathologyReportCommand(_preliminaryReportId, "Adding note.", "Reason");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PathologyReport.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
