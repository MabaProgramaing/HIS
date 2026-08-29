using GreenLand.Application.Features.Hr.WorkCalendars;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.WorkCalendars;

/// <summary>First test coverage for the resolver that replaced <c>Shift.WeekendDay1</c>/<c>WeekendDay2</c>
/// (P2 gap-analysis finding, spec §46.1: two shifts at the same facility could disagree on the weekend).</summary>
public sealed class WorkCalendarResolverTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public WorkCalendarResolverTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    [Fact]
    public async Task ResolveAsync_NoCalendarConfigured_ReturnsHardcodedDefaults()
    {
        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(WorkCalendarResolver.DefaultWeekendDay1, weekendDay1);
        Assert.Equal(WorkCalendarResolver.DefaultWeekendDay2, weekendDay2);
    }

    [Fact]
    public async Task ResolveAsync_FacilitySpecificCalendarActive_WinsOverCompanyWideAndDefault()
    {
        var companyWide = WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Friday, DayOfWeek.Saturday);
        var facilitySpecific = WorkCalendar.Create(_facilityId, new DateOnly(2026, 1, 1), DayOfWeek.Sunday, DayOfWeek.Monday);
        _fixture.DbContext.AddRange(companyWide, facilitySpecific);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(DayOfWeek.Sunday, weekendDay1);
        Assert.Equal(DayOfWeek.Monday, weekendDay2);
    }

    [Fact]
    public async Task ResolveAsync_NoFacilitySpecificCalendar_FallsBackToCompanyWide()
    {
        var companyWide = WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Saturday, DayOfWeek.Sunday);
        _fixture.DbContext.Add(companyWide);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(DayOfWeek.Saturday, weekendDay1);
        Assert.Equal(DayOfWeek.Sunday, weekendDay2);
    }

    [Fact]
    public async Task ResolveAsync_ResolvesTheVersionEffectiveAsOfTheGivenDate_NotTheLatestOne()
    {
        var original = WorkCalendar.Create(_facilityId, new DateOnly(2026, 1, 1), DayOfWeek.Friday, DayOfWeek.Saturday);
        var revision = WorkCalendar.Create(_facilityId, new DateOnly(2026, 9, 1), DayOfWeek.Sunday, DayOfWeek.Monday);
        _fixture.DbContext.AddRange(original, revision);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(DayOfWeek.Friday, weekendDay1);
        Assert.Equal(DayOfWeek.Saturday, weekendDay2);
    }

    public void Dispose() => _fixture.Dispose();
}
