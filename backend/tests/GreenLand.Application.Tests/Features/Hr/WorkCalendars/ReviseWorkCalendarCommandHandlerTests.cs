using GreenLand.Application.Features.Hr.WorkCalendars.Commands.ReviseWorkCalendar;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.WorkCalendars;

/// <summary>P2 gap-analysis finding (spec §46.1): weekend definitions lived per-shift with no revision
/// history. First test coverage this handler has ever had.</summary>
public sealed class ReviseWorkCalendarCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _previousCalendarId;

    public ReviseWorkCalendarCommandHandlerTests()
    {
        var calendar = WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Friday, DayOfWeek.Saturday);
        _fixture.DbContext.WorkCalendars.Add(calendar);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _previousCalendarId = calendar.Id;
    }

    private ReviseWorkCalendarCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ProspectiveEffectiveDate_CreatesNewRowLeavingPreviousUntouched()
    {
        var result = await CreateHandler().Handle(
            new ReviseWorkCalendarCommand(_previousCalendarId, new DateOnly(2026, 6, 1), DayOfWeek.Sunday, DayOfWeek.Monday), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.NotEqual(_previousCalendarId, result.Value);

        var previous = _fixture.DbContext.WorkCalendars.Single(c => c.Id == _previousCalendarId);
        Assert.Equal(DayOfWeek.Friday, previous.WeekendDay1);
        Assert.Equal(DayOfWeek.Saturday, previous.WeekendDay2);

        var revision = _fixture.DbContext.WorkCalendars.Single(c => c.Id == result.Value);
        Assert.Equal(DayOfWeek.Sunday, revision.WeekendDay1);
        Assert.Equal(DayOfWeek.Monday, revision.WeekendDay2);
        Assert.Equal(new DateOnly(2026, 6, 1), revision.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_Fails()
    {
        var result = await CreateHandler().Handle(
            new ReviseWorkCalendarCommand(_previousCalendarId, new DateOnly(2026, 1, 1), DayOfWeek.Sunday, DayOfWeek.Monday), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkCalendar.EffectiveDateMustBeProspective", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPreviousCalendar_Fails()
    {
        var result = await CreateHandler().Handle(
            new ReviseWorkCalendarCommand(Guid.NewGuid(), new DateOnly(2026, 6, 1), DayOfWeek.Sunday, DayOfWeek.Monday), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkCalendar.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
