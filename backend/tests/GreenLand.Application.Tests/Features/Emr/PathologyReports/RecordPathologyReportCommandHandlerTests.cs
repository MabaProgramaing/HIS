using GreenLand.Application.Features.Emr.PathologyReports.Commands.RecordPathologyReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.PathologyReports;

public class RecordPathologyReportCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public RecordPathologyReportCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsReport()
    {
        var handler = new RecordPathologyReportCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new RecordPathologyReportCommand(_patientId, "Skin biopsy, left forearm", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var report = await _fixture.DbContext.PathologyReports.FindAsync(result.Value);
        Assert.NotNull(report);
        Assert.Equal(PathologyReportStatus.Preliminary, report!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new RecordPathologyReportCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new RecordPathologyReportCommand(Guid.NewGuid(), "Skin biopsy", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
