using GreenLand.Application.Features.Hr.LeavePolicies;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.LeavePolicies;

/// <summary>
/// P1 gap-analysis finding: "No policy versioning anywhere — leave/payroll/overtime policy records are
/// mutated in place with no effective-dating, so a rule change silently affects how past periods would be
/// explained/recalculated." <see cref="LeavePolicy"/>'s own doc comment already claimed edits were
/// "prospective only," but nothing enforced it before this fix. Confirmed via grep to have had zero test
/// coverage before this file.
/// </summary>
public sealed class LeavePolicyMatcherTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _leaveTypeId;

    public LeavePolicyMatcherTests()
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);
        _fixture.DbContext.LeaveTypes.Add(leaveType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _leaveTypeId = leaveType.Id;
    }

    private LeavePolicy SeedPolicy(DateOnly effectiveFrom, decimal accrualAmountPerPeriod)
    {
        var policy = LeavePolicy.Create(
            _leaveTypeId, effectiveFrom, null, null, null, null,
            10m, AccrualFrequency.Monthly, accrualAmountPerPeriod, false, null, null, null, false, null, null, null, false, false, null, false, null);

        _fixture.DbContext.LeavePolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return policy;
    }

    [Fact]
    public async Task MatchAsync_SingleVersion_ReturnsIt()
    {
        SeedPolicy(new DateOnly(2026, 1, 1), 0.83m);

        var match = await LeavePolicyMatcher.MatchAsync(
            _fixture.DbContext, _leaveTypeId, null, EmployeeType.FullTime, Gender.Female, null, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(0.83m, match.AccrualAmountPerPeriod);
    }

    [Fact]
    public async Task MatchAsync_AsOfDateBeforeRevisionTakesEffect_ReturnsTheOlderVersion()
    {
        SeedPolicy(new DateOnly(2026, 1, 1), 0.83m);
        SeedPolicy(new DateOnly(2026, 6, 1), 1.25m); // a revision effective mid-year

        // Re-running a computation for a date before the revision took effect must still resolve the OLD
        // rate -- this is the entire point of the fix: editing the policy today must never retroactively
        // change how an already-elapsed period is explained.
        var match = await LeavePolicyMatcher.MatchAsync(
            _fixture.DbContext, _leaveTypeId, null, EmployeeType.FullTime, Gender.Female, null, new DateOnly(2026, 3, 1), CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(0.83m, match.AccrualAmountPerPeriod);
    }

    [Fact]
    public async Task MatchAsync_AsOfDateOnOrAfterRevisionTakesEffect_ReturnsTheNewerVersion()
    {
        SeedPolicy(new DateOnly(2026, 1, 1), 0.83m);
        SeedPolicy(new DateOnly(2026, 6, 1), 1.25m);

        var match = await LeavePolicyMatcher.MatchAsync(
            _fixture.DbContext, _leaveTypeId, null, EmployeeType.FullTime, Gender.Female, null, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1.25m, match.AccrualAmountPerPeriod);
    }

    [Fact]
    public async Task MatchAsync_AsOfDateBeforeAnyVersionExists_ReturnsNull()
    {
        SeedPolicy(new DateOnly(2026, 6, 1), 1.25m);

        var match = await LeavePolicyMatcher.MatchAsync(
            _fixture.DbContext, _leaveTypeId, null, EmployeeType.FullTime, Gender.Female, null, new DateOnly(2026, 1, 1), CancellationToken.None);

        Assert.Null(match);
    }

    public void Dispose() => _fixture.Dispose();
}
