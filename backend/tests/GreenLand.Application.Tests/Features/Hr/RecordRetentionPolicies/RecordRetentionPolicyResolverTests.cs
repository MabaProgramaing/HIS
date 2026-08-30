using GreenLand.Application.Features.Hr.RecordRetentionPolicies;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.RecordRetentionPolicies;

/// <summary>First test coverage for the retention-period resolver (spec §52). Unlike
/// <c>SchedulingPolicyResolver</c>/<c>WorkCalendarResolver</c>, this resolver has no third, hardcoded-default
/// fallback -- a category with no configured policy must resolve to null, never an invented number of years.</summary>
public sealed class RecordRetentionPolicyResolverTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public RecordRetentionPolicyResolverTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    [Fact]
    public async Task ResolveRetentionYearsAsync_NoPolicyConfigured_ReturnsNull()
    {
        var years = await RecordRetentionPolicyResolver.ResolveRetentionYearsAsync(
            _fixture.DbContext, RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Null(years);
    }

    [Fact]
    public async Task ResolveRetentionYearsAsync_FacilitySpecificPolicyActive_WinsOverCompanyWide()
    {
        var companyWide = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 5);
        var facilitySpecific = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 1, 1), 10);
        _fixture.DbContext.AddRange(companyWide, facilitySpecific);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var years = await RecordRetentionPolicyResolver.ResolveRetentionYearsAsync(
            _fixture.DbContext, RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(10, years);
    }

    [Fact]
    public async Task ResolveRetentionYearsAsync_NoFacilitySpecificPolicy_FallsBackToCompanyWide()
    {
        var companyWide = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 7);
        _fixture.DbContext.Add(companyWide);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var years = await RecordRetentionPolicyResolver.ResolveRetentionYearsAsync(
            _fixture.DbContext, RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(7, years);
    }

    [Fact]
    public async Task ResolveRetentionYearsAsync_ResolvesTheVersionEffectiveAsOfTheGivenDate_NotTheLatestOne()
    {
        var original = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 1, 1), 5);
        var revision = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 9, 1), 10);
        _fixture.DbContext.AddRange(original, revision);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var years = await RecordRetentionPolicyResolver.ResolveRetentionYearsAsync(
            _fixture.DbContext, RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal(5, years);
    }

    [Fact]
    public async Task ResolveRetentionYearsAsync_DifferentCategoryPolicy_IsIgnored()
    {
        var payrollPolicy = RecordRetentionPolicy.Create(RecordRetentionCategory.PayrollRecords, null, new DateOnly(2026, 1, 1), 10);
        _fixture.DbContext.Add(payrollPolicy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var years = await RecordRetentionPolicyResolver.ResolveRetentionYearsAsync(
            _fixture.DbContext, RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Null(years);
    }

    public void Dispose() => _fixture.Dispose();
}
