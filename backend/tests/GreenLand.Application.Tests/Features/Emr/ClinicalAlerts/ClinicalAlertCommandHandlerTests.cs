using GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.AcknowledgeClinicalAlert;
using GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.OverrideClinicalAlert;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalAlerts;

public class ClinicalAlertCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _userId;

    public ClinicalAlertCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var user = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(user);
        _userId = user.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid SeedActiveAlert()
    {
        var alert = ClinicalAlert.Create(
            _patientId, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
            "Patient has an active allergy to Penicillin", "AllergyWarningRule", 1);

        _fixture.DbContext.ClinicalAlerts.Add(alert);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return alert.Id;
    }

    [Fact]
    public async Task Acknowledge_WithActiveAlert_SetsStatusAcknowledged()
    {
        var alertId = SeedActiveAlert();

        var handler = new AcknowledgeClinicalAlertCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = _userId }, new FakeDateTimeProvider());
        var result = await handler.Handle(new AcknowledgeClinicalAlertCommand(alertId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var alert = await _fixture.DbContext.ClinicalAlerts.FindAsync(alertId);
        Assert.Equal(ClinicalAlertStatus.Acknowledged, alert!.Status);
        Assert.Equal(_userId, alert.AcknowledgedBy);
    }

    [Fact]
    public async Task Acknowledge_AfterAlreadyAcknowledged_FailsConflict()
    {
        var alertId = SeedActiveAlert();

        var handler = new AcknowledgeClinicalAlertCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = _userId }, new FakeDateTimeProvider());
        await handler.Handle(new AcknowledgeClinicalAlertCommand(alertId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new AcknowledgeClinicalAlertCommand(alertId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalAlert.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Acknowledge_UnknownAlert_FailsNotFound()
    {
        var handler = new AcknowledgeClinicalAlertCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = _userId }, new FakeDateTimeProvider());

        var result = await handler.Handle(new AcknowledgeClinicalAlertCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalAlert.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Override_WithActiveAlert_SetsStatusOverriddenWithReason()
    {
        var alertId = SeedActiveAlert();

        var handler = new OverrideClinicalAlertCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = _userId }, new FakeDateTimeProvider());
        var result = await handler.Handle(new OverrideClinicalAlertCommand(alertId, "Prescriber confirmed tolerance"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var alert = await _fixture.DbContext.ClinicalAlerts.FindAsync(alertId);
        Assert.Equal(ClinicalAlertStatus.Overridden, alert!.Status);
        Assert.Equal(_userId, alert.OverriddenBy);
        Assert.Equal("Prescriber confirmed tolerance", alert.OverrideReason);
    }

    [Fact]
    public async Task Override_AfterAlreadyOverridden_FailsConflict()
    {
        var alertId = SeedActiveAlert();

        var handler = new OverrideClinicalAlertCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = _userId }, new FakeDateTimeProvider());
        await handler.Handle(new OverrideClinicalAlertCommand(alertId, "First override"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new OverrideClinicalAlertCommand(alertId, "Second override"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalAlert.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
