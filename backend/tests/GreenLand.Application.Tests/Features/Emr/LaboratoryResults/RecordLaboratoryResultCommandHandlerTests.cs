using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.RecordLaboratoryResult;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.LaboratoryResults;

public class RecordLaboratoryResultCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _orderId;

    public RecordLaboratoryResultCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var order = ClinicalOrder.Create(_patientId, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Rule out infection", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);
        _orderId = order.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsResult()
    {
        var handler = new RecordLaboratoryResultCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new RecordLaboratoryResultCommand(
            _patientId, _orderId, LaboratoryDomain.Chemistry, "Glucose", null, null, null, null, 95m, null, "mg/dL", "70-100", false, false, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var labResult = await _fixture.DbContext.LaboratoryResults.FindAsync(result.Value);
        Assert.NotNull(labResult);
        Assert.Equal(LaboratoryResultStatus.Preliminary, labResult!.Status);
    }

    [Fact]
    public async Task Handle_WithOrderBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new RecordLaboratoryResultCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new RecordLaboratoryResultCommand(
            otherPatient.Id, _orderId, LaboratoryDomain.Chemistry, "Glucose", null, null, null, null, 95m, null, "mg/dL", "70-100", false, false, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LaboratoryResult.InvalidOrder", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
