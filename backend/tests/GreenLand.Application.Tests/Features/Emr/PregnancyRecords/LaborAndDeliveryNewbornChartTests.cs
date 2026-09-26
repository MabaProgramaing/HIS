using GreenLand.Application.Features.Emr.PregnancyRecords;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.PregnancyRecords;

/// <summary>
/// A newborn can be linked to its own patient chart, and the delivery response says so (HIS-216).
///
/// <para>
/// <b>What was wrong, and why it was user-visible rather than dead code.</b>
/// <c>NewbornRecord.LinkNewbornChart</c> is the <b>only</b> writer of <c>NewbornPatientId</c> and had
/// <b>zero callers</b> in <c>src</c> and <c>tests</c>; the factory beside it does not set the field either.
/// But the field <i>is</i> read — it sits on <see cref="NewbornDto"/> and is projected into every delivery
/// response — so <b>every delivery reported a newborn-chart link that was permanently null</b>. The read side
/// reported a field the write side had no way to fill.
/// </para>
///
/// <para>
/// <b>Clinically:</b> after a birth, nobody reading the delivery could navigate to the baby's record, and
/// nobody auditing the baby's record could reach the delivery that produced it.
/// </para>
///
/// <para>
/// <b>The fix follows the entity's design rather than changing it.</b> The link is a separate command, not a
/// parameter on <c>RecordDeliveryCommand</c>, because <c>LinkNewbornChart</c> guards with <i>"This newborn is
/// already linked to a patient chart"</i> — which says the link happens <i>later</i>. A baby is registered as
/// a patient after the delivery is recorded, so requiring the chart at delivery time would be the wrong
/// order.
/// </para>
/// </summary>
public class LaborAndDeliveryNewbornChartTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _motherId;
    private readonly Guid _pregnancyId;

    public LaborAndDeliveryNewbornChartTests()
    {
        var user = AppUser.Create(
            "midwife.rana", "hash", PersonName.Create("Rana", "Khalil"), ContactInfo.Create("rana@example.com"));
        var mother = Patient.Create(PersonName.Create("Salma", "Nassar"), new DateOnly(1994, 5, 20), BiologicalSex.Female);
        var pregnancy = PregnancyRecord.Create(mother.Id, new DateOnly(2026, 9, 10), 2, 1);

        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.Patients.Add(mother);
        _fixture.DbContext.PregnancyRecords.Add(pregnancy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = user.Id;
        _motherId = mother.Id;
        _pregnancyId = pregnancy.Id;
    }

    private LinkNewbornChartCommandHandler LinkHandler() => new(_fixture.DbContext);

    /// <summary>
    /// A delivery with one live birth, through the real commands, and the newborn record it produced. The
    /// point of going through the commands is that the newborn's id has to be the one the delivery response
    /// will later report.
    /// </summary>
    private async Task<Guid> DeliverOneNewbornAsync()
    {
        var labor = await new StartLaborCommandHandler(_fixture.DbContext, _clock)
            .Handle(new StartLaborCommand(_pregnancyId, null, null), CancellationToken.None);

        Assert.True(labor.IsSuccess, labor.IsFailure ? labor.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var delivery = await new RecordDeliveryCommandHandler(_fixture.DbContext, _currentUser, _clock)
            .Handle(
                new RecordDeliveryCommand(
                    labor.Value, null, DeliveryMode.SpontaneousVaginal, PerineumOutcome.Intact, true, 250, null,
                    [new NewbornInput(NewbornSex.Female, BirthOutcome.LiveBirth, 3150, 8, 9, null, false, null)]),
                CancellationToken.None);

        Assert.True(delivery.IsSuccess, delivery.IsFailure ? delivery.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.NewbornRecords.AsNoTracking().Select(n => n.Id).SingleAsync();
    }

    /// <summary>The baby's own chart, registered after the delivery, which is the real sequence.</summary>
    private async Task<Guid> RegisterBabyChartAsync()
    {
        var baby = Patient.Create(PersonName.Create("Baby", "Nassar"), new DateOnly(2026, 9, 12), BiologicalSex.Female);

        _fixture.DbContext.Patients.Add(baby);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return baby.Id;
    }

    /// <summary>
    /// The newborn as the delivery response reports it — which is the assertion that matters, because the
    /// permanently-null DTO field is the user-visible defect, not the entity column behind it.
    /// </summary>
    private async Task<NewbornDto> ReportedNewbornAsync()
    {
        _fixture.DbContext.ChangeTracker.Clear();

        var workspace = await new GetLaborWorkspaceQueryHandler(_fixture.DbContext)
            .Handle(new GetLaborWorkspaceQuery(_motherId), CancellationToken.None);

        Assert.True(workspace.IsSuccess, workspace.IsFailure ? workspace.FirstError.Message : null);

        var episode = Assert.Single(workspace.Value);
        Assert.NotNull(episode.Delivery);

        return Assert.Single(episode.Delivery!.Newborns);
    }

    // ---- (a) and (b) the link happens, and the response reports it -----------------------------------

    [Fact]
    public async Task ANewbornCanBeLinkedToItsOwnChart_AndTheDeliveryResponseThenReportsIt()
    {
        var newbornId = await DeliverOneNewbornAsync();
        var babyChartId = await RegisterBabyChartAsync();

        // The defect, first: the response reports the field and it is null, because nothing could fill it.
        Assert.Null((await ReportedNewbornAsync()).NewbornPatientId);

        var result = await LinkHandler().Handle(
            new LinkNewbornChartCommand(newbornId, babyChartId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        // Asserted on the DTO rather than the entity, because the permanently-null response is the defect.
        Assert.Equal(babyChartId, (await ReportedNewbornAsync()).NewbornPatientId);
    }

    // ---- (c) a second link is refused, by behaviour ---------------------------------------------------

    [Fact]
    public async Task LinkingASecondTime_IsRefused_AndTheFirstLinkStands()
    {
        // Asserted by behaviour rather than by a bare throw: the refusal has a code a caller can act on, and
        // -- the part worth pinning -- the original link is still the one reported afterwards. A guard that
        // refuses but corrupts on the way out would pass a throw-only test.
        var newbornId = await DeliverOneNewbornAsync();
        var firstChartId = await RegisterBabyChartAsync();
        var secondChartId = await RegisterBabyChartAsync();

        Assert.True((await LinkHandler().Handle(
            new LinkNewbornChartCommand(newbornId, firstChartId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await LinkHandler().Handle(
            new LinkNewbornChartCommand(newbornId, secondChartId), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Newborn.LinkChart", second.FirstError.Code);
        Assert.Contains("already linked", second.FirstError.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(firstChartId, (await ReportedNewbornAsync()).NewbornPatientId);
    }

    // ---- (d) Guid.Empty is refused --------------------------------------------------------------------

    [Fact]
    public async Task AnEmptyChartId_IsRefused()
    {
        var newbornId = await DeliverOneNewbornAsync();

        var result = await LinkHandler().Handle(
            new LinkNewbornChartCommand(newbornId, Guid.Empty), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Null((await ReportedNewbornAsync()).NewbornPatientId);
    }

    [Fact]
    public async Task AChartThatDoesNotExist_IsRefused()
    {
        // NewbornPatientId carries no foreign key, so nothing at the database level would stop a dangling id
        // -- and a link pointing at no chart is this same defect one step along: a field the response reports
        // and nobody can follow.
        var newbornId = await DeliverOneNewbornAsync();

        var result = await LinkHandler().Handle(
            new LinkNewbornChartCommand(newbornId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Newborn.ChartNotFound", result.FirstError.Code);
        Assert.Null((await ReportedNewbornAsync()).NewbornPatientId);
    }

    [Fact]
    public async Task ANewbornRecordThatDoesNotExist_IsNotFound()
    {
        await DeliverOneNewbornAsync();
        var babyChartId = await RegisterBabyChartAsync();

        var result = await LinkHandler().Handle(
            new LinkNewbornChartCommand(Guid.NewGuid(), babyChartId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Newborn.NotFound", result.FirstError.Code);
    }

    // ---- (e) an unlinked newborn still reports null ---------------------------------------------------

    [Fact]
    public async Task ANewbornThatWasNeverLinked_StillReportsNull()
    {
        // Pinned so the fix cannot invent a value. Most newborns are in this state at any moment -- the
        // delivery is recorded first and the chart is created afterwards -- so null is the correct answer,
        // not a gap.
        await DeliverOneNewbornAsync();

        Assert.Null((await ReportedNewbornAsync()).NewbornPatientId);
    }

    [Fact]
    public async Task LinkingOneOfTwins_LeavesTheOtherUnlinked()
    {
        // Twins are the case where a single shared field would show up as a bug. Each newborn record carries
        // its own link, and one baby being registered first must not tie the other to the same chart.
        var labor = await new StartLaborCommandHandler(_fixture.DbContext, _clock)
            .Handle(new StartLaborCommand(_pregnancyId, null, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await new RecordDeliveryCommandHandler(_fixture.DbContext, _currentUser, _clock)
            .Handle(
                new RecordDeliveryCommand(
                    labor.Value, null, DeliveryMode.SpontaneousVaginal, PerineumOutcome.FirstDegreeTear, true, 300, null,
                    [
                        new NewbornInput(NewbornSex.Female, BirthOutcome.LiveBirth, 2600, 8, 9, null, false, null),
                        new NewbornInput(NewbornSex.Male, BirthOutcome.LiveBirth, 2450, 7, 9, null, true, null),
                    ]),
                CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var firstBorn = await _fixture.DbContext.NewbornRecords.AsNoTracking()
            .Where(n => n.BirthOrder == 1).Select(n => n.Id).SingleAsync();
        var babyChartId = await RegisterBabyChartAsync();

        Assert.True((await LinkHandler().Handle(
            new LinkNewbornChartCommand(firstBorn, babyChartId), CancellationToken.None)).IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var workspace = await new GetLaborWorkspaceQueryHandler(_fixture.DbContext)
            .Handle(new GetLaborWorkspaceQuery(_motherId), CancellationToken.None);

        var newborns = Assert.Single(workspace.Value).Delivery!.Newborns;

        Assert.Equal(2, newborns.Count);
        Assert.Equal(babyChartId, Assert.Single(newborns, n => n.BirthOrder == 1).NewbornPatientId);
        Assert.Null(Assert.Single(newborns, n => n.BirthOrder == 2).NewbornPatientId);
    }

    public void Dispose() => _fixture.Dispose();
}
