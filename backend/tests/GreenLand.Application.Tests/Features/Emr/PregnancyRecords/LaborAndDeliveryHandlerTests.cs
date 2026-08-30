using GreenLand.Application.Features.Emr.PregnancyRecords;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.PregnancyRecords;

public class LaborAndDeliveryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _patientId;
    private readonly Guid _pregnancyId;

    public LaborAndDeliveryHandlerTests()
    {
        var user = AppUser.Create("midwife.rana", "hash", PersonName.Create("Rana", "Khalil"), ContactInfo.Create("rana@example.com"));
        var patient = Patient.Create(PersonName.Create("Salma", "Nassar"), new DateOnly(1994, 5, 20), BiologicalSex.Female);
        var pregnancy = PregnancyRecord.Create(patient.Id, new DateOnly(2026, 9, 10), 2, 1);

        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.PregnancyRecords.Add(pregnancy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = user.Id;
        _patientId = patient.Id;
        _pregnancyId = pregnancy.Id;
    }

    private async Task<Guid> StartLaborAsync()
    {
        var handler = new StartLaborCommandHandler(_fixture.DbContext, _clock);
        var result = await handler.Handle(new StartLaborCommand(_pregnancyId, null, null), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task StartLabor_SecondActiveLabor_IsRefused()
    {
        await StartLaborAsync();

        var handler = new StartLaborCommandHandler(_fixture.DbContext, _clock);
        var second = await handler.Handle(new StartLaborCommand(_pregnancyId, null, null), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Labor.AlreadyActive", second.FirstError.Code);
    }

    [Fact]
    public async Task StartLabor_OnConcludedPregnancy_IsRefused()
    {
        var pregnancy = await _fixture.DbContext.PregnancyRecords.FindAsync(_pregnancyId);
        pregnancy!.Conclude(PregnancyStatus.MiscarriedOrLost, new DateOnly(2026, 4, 1), null);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new StartLaborCommandHandler(_fixture.DbContext, _clock);
        var result = await handler.Handle(new StartLaborCommand(_pregnancyId, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Labor.PregnancyConcluded", result.FirstError.Code);
    }

    [Fact]
    public async Task Observations_AreRecordedAndReturnedInTimeOrder()
    {
        var laborId = await StartLaborAsync();
        var handler = new RecordLaborObservationCommandHandler(_fixture.DbContext, _currentUser, _clock);

        var later = await handler.Handle(new RecordLaborObservationCommand(
            laborId, DateTimeOffset.UtcNow, 6, 2, 138, 3, 40, LiquorState.Clear, 0, 88, 118, 74, 36.8m, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var earlier = await handler.Handle(new RecordLaborObservationCommand(
            laborId, DateTimeOffset.UtcNow.AddHours(-2), 4, 3, 142, 2, 30, LiquorState.MembranesIntact, null, 82, 120, 76, null, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(later.IsSuccess);
        Assert.True(earlier.IsSuccess);

        var workspace = await new GetLaborWorkspaceQueryHandler(_fixture.DbContext)
            .Handle(new GetLaborWorkspaceQuery(_patientId), CancellationToken.None);

        var episode = Assert.Single(workspace.Value);
        Assert.Equal(2, episode.Observations.Count);
        Assert.Equal(4, episode.Observations[0].CervicalDilationCm);
        Assert.Equal(6, episode.Observations[1].CervicalDilationCm);
        Assert.Equal("Rana Khalil", episode.Observations[0].RecordedByName);
    }

    [Fact]
    public async Task RecordDelivery_ClosesLabor_AddsNewborns_AndConcludesPregnancy()
    {
        var laborId = await StartLaborAsync();

        var handler = new RecordDeliveryCommandHandler(_fixture.DbContext, _currentUser, _clock);
        var result = await handler.Handle(new RecordDeliveryCommand(
            laborId, null, DeliveryMode.SpontaneousVaginal, PerineumOutcome.FirstDegreeTear, true, 300, null,
            [
                new NewbornInput(NewbornSex.Female, BirthOutcome.LiveBirth, 3150, 8, 9, null, false, null),
                new NewbornInput(NewbornSex.Male, BirthOutcome.LiveBirth, 2870, 7, 9, null, true, null),
            ]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);

        var labor = await _fixture.DbContext.LaborRecords.FindAsync(laborId);
        Assert.Equal(LaborStatus.Delivered, labor!.Status);

        var pregnancy = await _fixture.DbContext.PregnancyRecords.FindAsync(_pregnancyId);
        Assert.Equal(PregnancyStatus.Delivered, pregnancy!.Status);
        Assert.Contains("2 live birth(s)", pregnancy.Outcome);

        var workspace = await new GetLaborWorkspaceQueryHandler(_fixture.DbContext)
            .Handle(new GetLaborWorkspaceQuery(_patientId), CancellationToken.None);

        var episode = Assert.Single(workspace.Value);
        Assert.NotNull(episode.Delivery);
        Assert.Equal(2, episode.Delivery!.Newborns.Count);
        Assert.Equal([1, 2], episode.Delivery.Newborns.Select(n => n.BirthOrder).ToArray());
        Assert.Equal("Rana Khalil", episode.Delivery.AttendedByName);
    }

    [Fact]
    public async Task RecordObservation_AfterDelivery_IsRefused()
    {
        var laborId = await StartLaborAsync();

        await new RecordDeliveryCommandHandler(_fixture.DbContext, _currentUser, _clock).Handle(
            new RecordDeliveryCommand(
                laborId, null, DeliveryMode.ElectiveCaesarean, PerineumOutcome.Intact, null, null, null,
                [new NewbornInput(NewbornSex.Male, BirthOutcome.LiveBirth, 3400, 9, 10, null, false, null)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new RecordLaborObservationCommandHandler(_fixture.DbContext, _currentUser, _clock).Handle(
            new RecordLaborObservationCommand(laborId, null, 8, null, null, null, null, null, null, null, null, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Labor.NotActive", result.FirstError.Code);
    }

    [Fact]
    public async Task CancelLabor_LeavesThePregnancyActive()
    {
        var laborId = await StartLaborAsync();

        var result = await new CancelLaborCommandHandler(_fixture.DbContext).Handle(
            new CancelLaborCommand(laborId, "False labour."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);

        var labor = await _fixture.DbContext.LaborRecords.FindAsync(laborId);
        Assert.Equal(LaborStatus.Cancelled, labor!.Status);
        Assert.Equal("False labour.", labor.CancelledReason);

        var pregnancy = await _fixture.DbContext.PregnancyRecords.FindAsync(_pregnancyId);
        Assert.Equal(PregnancyStatus.Active, pregnancy!.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
