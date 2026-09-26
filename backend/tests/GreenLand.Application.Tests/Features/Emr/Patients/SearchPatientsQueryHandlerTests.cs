using GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class SearchPatientsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public SearchPatientsQueryHandlerTests()
    {
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female));
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female));
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Omar", "Haddad"), new DateOnly(1975, 1, 1), BiologicalSex.Male));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithNoSearch_ReturnsAllPatients()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeAuditService());

        var result = await handler.Handle(new SearchPatientsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Items.Count);
    }

    [Fact]
    public async Task Handle_FiltersByLastName()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeAuditService());

        var result = await handler.Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.All(result.Value.Items, p => Assert.Equal("Haddad", p.LastName));
    }

    [Fact]
    public async Task Handle_WithPageSizeSmallerThanResults_SetsHasMoreAndCursor()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeAuditService());

        var result = await handler.Handle(new SearchPatientsQuery(null, null, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.True(result.Value.HasMore);
        Assert.NotNull(result.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_MatchesOnDateOfBirth()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeAuditService());

        var result = await handler.Handle(new SearchPatientsQuery("1988-01-01", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var patient = Assert.Single(result.Value.Items);
        Assert.Equal("Salim", patient.LastName);
    }

    [Fact]
    public async Task Handle_ReturnsCurrentAdmissionAndLastEncounter()
    {
        var patient = _fixture.DbContext.Patients.Single(p => p.Name.LastName == "Salim");
        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        var ward = Ward.Create("W1", "Medical Ward");
        var room = Room.Create(ward.Id, "R12");
        var bed = Bed.Create(room.Id, "B3");
        _fixture.DbContext.AppUsers.Add(provider);
        _fixture.DbContext.Wards.Add(ward);
        _fixture.DbContext.Rooms.Add(room);
        _fixture.DbContext.Beds.Add(bed);
        _fixture.DbContext.Admissions.Add(Admission.Create(
            patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, provider.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-1)));
        _fixture.DbContext.Encounters.Add(Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Chest pain", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-1)));
        _fixture.DbContext.Encounters.Add(Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Old visit", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-400)));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new SearchPatientsQueryHandler(_fixture.DbContext, new FakeCurrentUserService(), new FakeAuditService());

        var result = await handler.Handle(new SearchPatientsQuery("Salim", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var hit = Assert.Single(result.Value.Items);
        Assert.True(hit.HasActiveAdmission);
        Assert.Equal("Medical Ward", hit.CurrentWardName);
        Assert.Equal("B3", hit.CurrentBedCode);
        Assert.Equal("Inpatient", hit.LastEncounterType);
    }

    public void Dispose() => _fixture.Dispose();
}
