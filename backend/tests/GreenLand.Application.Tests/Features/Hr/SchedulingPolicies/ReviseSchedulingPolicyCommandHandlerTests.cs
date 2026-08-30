using GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.ReviseSchedulingPolicy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.SchedulingPolicies;

/// <summary>P2 gap-analysis finding: the roster rule engine's rest/consecutive-days thresholds were
/// hardcoded constants with no revision history. First test coverage this handler has ever had.</summary>
public sealed class ReviseSchedulingPolicyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _previousPolicyId;

    public ReviseSchedulingPolicyCommandHandlerTests()
    {
        var policy = SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 11m, 6);
        _fixture.DbContext.SchedulingPolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _previousPolicyId = policy.Id;
    }

    private ReviseSchedulingPolicyCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ProspectiveEffectiveDate_CreatesNewRowLeavingPreviousUntouched()
    {
        var result = await CreateHandler().Handle(new ReviseSchedulingPolicyCommand(_previousPolicyId, new DateOnly(2026, 6, 1), 12m, 5), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.NotEqual(_previousPolicyId, result.Value);

        var previous = _fixture.DbContext.SchedulingPolicies.Single(p => p.Id == _previousPolicyId);
        Assert.Equal(11m, previous.MinimumRestHours);
        Assert.Equal(6, previous.MaxConsecutiveDays);

        var revision = _fixture.DbContext.SchedulingPolicies.Single(p => p.Id == result.Value);
        Assert.Equal(12m, revision.MinimumRestHours);
        Assert.Equal(5, revision.MaxConsecutiveDays);
        Assert.Equal(new DateOnly(2026, 6, 1), revision.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseSchedulingPolicyCommand(_previousPolicyId, new DateOnly(2026, 1, 1), 12m, 5), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SchedulingPolicy.EffectiveDateMustBeProspective", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPreviousPolicy_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseSchedulingPolicyCommand(Guid.NewGuid(), new DateOnly(2026, 6, 1), 12m, 5), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SchedulingPolicy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
