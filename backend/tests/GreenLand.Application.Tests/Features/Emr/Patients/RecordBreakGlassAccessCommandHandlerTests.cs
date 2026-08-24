using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class RecordBreakGlassAccessCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _auditService = new();
    private readonly Guid _userId = Guid.NewGuid();

    private RecordBreakGlassAccessCommandHandler CreateHandler() =>
        new(_fixture.DbContext, _auditService, new FakeCurrentUserService { UserId = _userId });

    [Fact]
    public async Task Handle_WithExistingPatient_WritesStrongAuditEvent()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new RecordBreakGlassAccessCommand(patient.Id, "Covering for absent on-call physician"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal(ClinicalAuditEventTypes.BreakGlassAccessRequested, auditEvent.EventType);
        Assert.Equal(_userId, auditEvent.ActorUserId);
        Assert.Equal(patient.Id, auditEvent.PatientId);
        Assert.Contains("Covering for absent on-call physician", auditEvent.Metadata);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound_AndWritesNoAuditEvent()
    {
        var result = await CreateHandler().Handle(new RecordBreakGlassAccessCommand(Guid.NewGuid(), "Emergency access"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
        Assert.Empty(_auditService.Events);
    }

    public void Dispose() => _fixture.Dispose();
}
