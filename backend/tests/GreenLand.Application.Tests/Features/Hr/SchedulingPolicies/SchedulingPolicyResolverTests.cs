using GreenLand.Application.Features.Hr.SchedulingPolicies;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.SchedulingPolicies;

/// <summary>First test coverage for the resolver that replaced RosterConflictDetector's/
/// ShiftSwapEligibilityChecker's hardcoded 11-hour/6-day constants (P2 gap-analysis finding).</summary>
public sealed class SchedulingPolicyResolverTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public SchedulingPolicyResolverTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    [Fact]
    public async Task ResolveAsync_NoPolicyConfigured_ReturnsHardcodedDefaults()
    {
        var (minimumRestHours, maxConsecutiveDays) = await SchedulingPolicyResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(SchedulingPolicyResolver.DefaultMinimumRestHours, minimumRestHours);
        Assert.Equal(SchedulingPolicyResolver.DefaultMaxConsecutiveDays, maxConsecutiveDays);
    }

    [Fact]
    public async Task ResolveAsync_FacilitySpecificPolicyActive_WinsOverCompanyWideAndDefault()
    {
        var companyWide = SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 10m, 5);
        var facilitySpecific = SchedulingPolicy.Create(_facilityId, new DateOnly(2026, 1, 1), 14m, 4);
        _fixture.DbContext.AddRange(companyWide, facilitySpecific);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (minimumRestHours, maxConsecutiveDays) = await SchedulingPolicyResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(14m, minimumRestHours);
        Assert.Equal(4, maxConsecutiveDays);
    }

    [Fact]
    public async Task ResolveAsync_NoFacilitySpecificPolicy_FallsBackToCompanyWide()
    {
        var companyWide = SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 10m, 5);
        _fixture.DbContext.Add(companyWide);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (minimumRestHours, maxConsecutiveDays) = await SchedulingPolicyResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(10m, minimumRestHours);
        Assert.Equal(5, maxConsecutiveDays);
    }

    [Fact]
    public async Task ResolveAsync_ResolvesTheVersionEffectiveAsOfTheGivenDate_NotTheLatestOne()
    {
        var original = SchedulingPolicy.Create(_facilityId, new DateOnly(2026, 1, 1), 11m, 6);
        var revision = SchedulingPolicy.Create(_facilityId, new DateOnly(2026, 9, 1), 12m, 5);
        _fixture.DbContext.AddRange(original, revision);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var (minimumRestHours, maxConsecutiveDays) = await SchedulingPolicyResolver.ResolveAsync(_fixture.DbContext, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(11m, minimumRestHours);
        Assert.Equal(6, maxConsecutiveDays);
    }

    public void Dispose() => _fixture.Dispose();
}
