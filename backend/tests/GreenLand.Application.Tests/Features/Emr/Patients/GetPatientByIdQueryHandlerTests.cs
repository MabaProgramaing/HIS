using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class GetPatientByIdQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _auditService = new();
    private readonly Guid _userId = Guid.NewGuid();

    private GetPatientByIdQueryHandler CreateHandler() =>
        new(_fixture.DbContext, _auditService, new FakeCurrentUserService { UserId = _userId });

    [Fact]
    public async Task Handle_WithExistingPatient_ReturnsDto()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Amina", result.Value.FirstName);
        Assert.Equal(patient.Mrn, result.Value.Mrn);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new GetPatientByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_DoesNotWriteAuditEvent()
    {
        await CreateHandler().Handle(new GetPatientByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task Handle_WithNormalPatient_WritesPatientChartViewedAuditEvent()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal(ClinicalAuditEventTypes.PatientChartViewed, auditEvent.EventType);
        Assert.Equal(_userId, auditEvent.ActorUserId);
        Assert.Equal(patient.Id, auditEvent.PatientId);
        Assert.Equal(nameof(Patient), auditEvent.EntityType);
        Assert.Equal(patient.Id, auditEvent.EntityId);
    }

    [Fact]
    public async Task Handle_WithSensitivePatient_WritesSensitivePatientChartAccessedAuditEvent()
    {
        var patient = Patient.Create(
            PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female,
            confidentialityLevel: PatientConfidentialityLevel.Restricted);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, auditEvent.EventType);
    }

    public void Dispose() => _fixture.Dispose();
}
