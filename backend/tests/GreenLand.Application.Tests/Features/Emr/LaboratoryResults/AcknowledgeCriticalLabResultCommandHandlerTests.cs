using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.AcknowledgeCriticalLabResult;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.LaboratoryResults;

public class AcknowledgeCriticalLabResultCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _criticalResultId;
    private readonly Guid _clinicianId;

    public AcknowledgeCriticalLabResultCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _clinicianId = provider.Id;

        var order = ClinicalOrder.Create(patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Stat, provider.Id, "Chest pain", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        var criticalResult = LaboratoryResult.Create(patient.Id, order.Id, LaboratoryDomain.Chemistry, "Potassium", numericResult: 6.8m, criticalFlag: true);
        _fixture.DbContext.LaboratoryResults.Add(criticalResult);
        _criticalResultId = criticalResult.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_OnCriticalResult_SetsAcknowledgement()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new AcknowledgeCriticalLabResultCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new AcknowledgeCriticalLabResultCommand(_criticalResultId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var labResult = await _fixture.DbContext.LaboratoryResults.FindAsync(_criticalResultId);
        Assert.Equal(_clinicianId, labResult!.CriticalAcknowledgedBy);
    }

    [Fact]
    public async Task Handle_CalledTwice_SecondCallFailsConflict()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new AcknowledgeCriticalLabResultCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        await handler.Handle(new AcknowledgeCriticalLabResultCommand(_criticalResultId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new AcknowledgeCriticalLabResultCommand(_criticalResultId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LaboratoryResult.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
