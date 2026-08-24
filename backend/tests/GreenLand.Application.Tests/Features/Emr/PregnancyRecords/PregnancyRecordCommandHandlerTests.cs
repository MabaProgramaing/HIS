using GreenLand.Application.Features.Emr.PregnancyRecords.Commands.ConcludePregnancyRecord;
using GreenLand.Application.Features.Emr.PregnancyRecords.Commands.CreatePregnancyRecord;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.PregnancyRecords;

public class PregnancyRecordCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public PregnancyRecordCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1995, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> CreateRecordAsync()
    {
        var handler = new CreatePregnancyRecordCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new CreatePregnancyRecordCommand(_patientId, new DateOnly(2027, 3, 15), 2, 1, new DateOnly(2026, 6, 8), null),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_WithValidRequest_CreatesActivePregnancyRecord()
    {
        var recordId = await CreateRecordAsync();

        var record = await _fixture.DbContext.PregnancyRecords.FindAsync(recordId);
        Assert.NotNull(record);
        Assert.Equal(PregnancyStatus.Active, record!.Status);
        Assert.Equal(2, record.Gravidity);
        Assert.Equal(1, record.Parity);
    }

    [Fact]
    public async Task Create_WithUnknownPatient_FailsNotFound()
    {
        var handler = new CreatePregnancyRecordCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new CreatePregnancyRecordCommand(Guid.NewGuid(), new DateOnly(2027, 3, 15), 1, 0, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Conclude_AsDelivered_Succeeds()
    {
        var recordId = await CreateRecordAsync();

        var handler = new ConcludePregnancyRecordCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(
            new ConcludePregnancyRecordCommand(recordId, PregnancyStatus.Delivered, new DateOnly(2027, 3, 10), "Live birth, vaginal delivery"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var record = await _fixture.DbContext.PregnancyRecords.FindAsync(recordId);
        Assert.Equal(PregnancyStatus.Delivered, record!.Status);
        Assert.Equal("Live birth, vaginal delivery", record.Outcome);
    }

    [Fact]
    public async Task Conclude_AlreadyConcluded_FailsConflict()
    {
        var recordId = await CreateRecordAsync();

        var handler = new ConcludePregnancyRecordCommandHandler(_fixture.UnitOfWork);
        await handler.Handle(new ConcludePregnancyRecordCommand(recordId, PregnancyStatus.Delivered, new DateOnly(2027, 3, 10), "Delivered"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(
            new ConcludePregnancyRecordCommand(recordId, PregnancyStatus.MiscarriedOrLost, new DateOnly(2027, 3, 12), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PregnancyRecord.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
