using GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;
using GreenLand.Application.Features.Hr.Privileges;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class OpenEncounterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly PhysicianClinicalStatusProvider _clinicalStatusProvider;

    public OpenEncounterCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();

        _clinicalStatusProvider = new PhysicianClinicalStatusProvider(_fixture.DbContext, new FakeDateTimeProvider());
    }

    private OpenEncounterCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider(), _clinicalStatusProvider);

    private Guid SeedEmployeeWithPrivilege(EmploymentStatus employmentStatus, bool isActive, PrivilegeGrantStatus? grantStatus)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Medical");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Surgery", OrgUnitType.Department);
        var job = Job.Create("SURG-DOC", "Surgeon", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Tarek", "Nasser"), Gender.Male, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        employee.ChangeStatus(employmentStatus);
        if (!isActive)
            employee.Deactivate();

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();

        if (grantStatus is not null)
        {
            var privilege = ClinicalPrivilege.Create("APPX", "Perform Appendectomy", null, "General Surgery", null);
            var grant = PrivilegeHistory.Create(employee.Id, privilege.Id, null, new DateOnly(2020, 1, 1), null, null);

            if (grantStatus == PrivilegeGrantStatus.Suspended)
                grant.Suspend();
            else if (grantStatus == PrivilegeGrantStatus.Revoked)
                grant.Revoke(new DateOnly(2024, 1, 1));
            else if (grantStatus == PrivilegeGrantStatus.Expired)
                grant.MarkExpired(new DateOnly(2024, 1, 1));

            _fixture.DbContext.AddRange(privilege, grant);
            _fixture.DbContext.SaveChanges();
        }

        _fixture.DbContext.ChangeTracker.Clear();
        return employee.Id;
    }

    [Fact]
    public async Task Handle_WithExistingPatient_OpensEncounter()
    {
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(result.Value);
        Assert.NotNull(encounter);
        Assert.Equal(EncounterStatus.InProgress, encounter!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(Guid.NewGuid(), EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithNullProviderId_OpensEncounter()
    {
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithProviderIdNotAnHrEmployee_OpensEncounterUnaffected()
    {
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, Guid.NewGuid(), null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithActiveProviderAndActivePrivilege_OpensEncounter()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, PrivilegeGrantStatus.Active);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithActiveProviderAndNoPrivilegesAtAll_OpensEncounter()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, grantStatus: null);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithInactiveProviderEmployee_FailsConflict()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Terminated, isActive: false, PrivilegeGrantStatus.Active);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.ProviderNotActive", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithSuspendedOnlyPrivilege_FailsConflict()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, PrivilegeGrantStatus.Suspended);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.ProviderPrivilegesUnavailable", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithRevokedOnlyPrivilege_FailsConflict()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, PrivilegeGrantStatus.Revoked);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.ProviderPrivilegesUnavailable", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithExpiredOnlyPrivilege_FailsConflict()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, PrivilegeGrantStatus.Expired);
        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.ProviderPrivilegesUnavailable", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AfterPrivilegeReinstated_OpensEncounterAgain()
    {
        var providerId = SeedEmployeeWithPrivilege(EmploymentStatus.Active, isActive: true, PrivilegeGrantStatus.Suspended);
        var grant = _fixture.DbContext.PrivilegeHistories.Single(h => h.EmployeeId == providerId);
        grant.Reinstate();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = CreateHandler();

        var command = new OpenEncounterCommand(
            _patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, providerId, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
