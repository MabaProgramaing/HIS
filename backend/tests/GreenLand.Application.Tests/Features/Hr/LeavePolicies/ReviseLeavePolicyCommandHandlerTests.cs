using GreenLand.Application.Features.Hr.LeavePolicies.Commands.ReviseLeavePolicy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.LeavePolicies;

/// <summary>
/// Replaces the old in-place UpdateLeavePolicyCommand (P1 gap-analysis finding: policy versioning). First
/// test coverage this handler has ever had.
/// </summary>
public sealed class ReviseLeavePolicyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _previousPolicyId;
    private readonly Guid _leaveTypeId;

    public ReviseLeavePolicyCommandHandlerTests()
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);
        var policy = LeavePolicy.Create(
            leaveType.Id, new DateOnly(2026, 1, 1), null, null, null, null,
            10m, AccrualFrequency.Monthly, 0.83m, false, null, null, null, false, null, null, null, false, false, null, false, null);

        _fixture.DbContext.AddRange(leaveType, policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _previousPolicyId = policy.Id;
        _leaveTypeId = leaveType.Id;
    }

    private ReviseLeavePolicyCommandHandler CreateHandler(DateTimeOffset? now = null) =>
        new(_fixture.UnitOfWork, new MutableDateTimeProvider(now ?? new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    private static ReviseLeavePolicyCommand BuildCommand(Guid previousPolicyId, DateOnly effectiveFrom) => new(
        previousPolicyId, effectiveFrom, null, null, null, null,
        15m, AccrualFrequency.Monthly, 1.25m, false, null, null, null, false, null, null, null, false, false, null, false, null);

    [Fact]
    public async Task Handle_ProspectiveEffectiveDate_CreatesNewRowLeavingPreviousUntouched()
    {
        var command = BuildCommand(_previousPolicyId, new DateOnly(2026, 6, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.NotEqual(_previousPolicyId, result.Value);

        var previous = _fixture.DbContext.LeavePolicies.Single(p => p.Id == _previousPolicyId);
        Assert.Equal(0.83m, previous.AccrualAmountPerPeriod); // untouched

        var revision = _fixture.DbContext.LeavePolicies.Single(p => p.Id == result.Value);
        Assert.Equal(1.25m, revision.AccrualAmountPerPeriod);
        Assert.Equal(_leaveTypeId, revision.LeaveTypeId);
        Assert.Equal(new DateOnly(2026, 6, 1), revision.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_Fails()
    {
        var command = BuildCommand(_previousPolicyId, new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeavePolicy.EffectiveDateMustBeProspective", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPreviousPolicy_Fails()
    {
        var command = BuildCommand(Guid.NewGuid(), new DateOnly(2026, 6, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeavePolicy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
