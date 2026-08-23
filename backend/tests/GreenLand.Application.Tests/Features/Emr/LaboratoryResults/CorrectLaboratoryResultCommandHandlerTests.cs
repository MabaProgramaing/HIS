using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.CorrectLaboratoryResult;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.LaboratoryResults;

public class CorrectLaboratoryResultCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _finalResultId;
    private readonly Guid _preliminaryResultId;
    private readonly Guid _clinicianId;

    public CorrectLaboratoryResultCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _clinicianId = provider.Id;

        var order = ClinicalOrder.Create(patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Rule out infection", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        var finalResult = LaboratoryResult.Create(patient.Id, order.Id, LaboratoryDomain.Chemistry, "Glucose", numericResult: 95m);
        finalResult.Verify(provider.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.LaboratoryResults.Add(finalResult);
        _finalResultId = finalResult.Id;

        var preliminaryResult = LaboratoryResult.Create(patient.Id, order.Id, LaboratoryDomain.Chemistry, "Sodium", numericResult: 140m);
        _fixture.DbContext.LaboratoryResults.Add(preliminaryResult);
        _preliminaryResultId = preliminaryResult.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_OnFinalResult_CreatesLinkedCorrection()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new CorrectLaboratoryResultCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new CorrectLaboratoryResultCommand(_finalResultId, 105m, null, true, false, "Repeat elevated", "Original entry error");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var correction = await _fixture.DbContext.LaboratoryResults.FindAsync(result.Value);
        Assert.NotNull(correction);
        Assert.Equal(LaboratoryResultStatus.Corrected, correction!.Status);
        Assert.Equal(_finalResultId, correction.CorrectsResultId);

        var original = await _fixture.DbContext.LaboratoryResults.FindAsync(_finalResultId);
        Assert.Equal(LaboratoryResultStatus.Final, original!.Status);
    }

    [Fact]
    public async Task Handle_OnPreliminaryResult_FailsConflict()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new CorrectLaboratoryResultCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new CorrectLaboratoryResultCommand(_preliminaryResultId, 141m, null, false, false, null, "Typo");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LaboratoryResult.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
