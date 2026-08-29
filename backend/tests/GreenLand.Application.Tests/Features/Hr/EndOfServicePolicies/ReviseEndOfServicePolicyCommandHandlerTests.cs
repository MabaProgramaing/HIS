using GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.ReviseEndOfServicePolicy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.EndOfServicePolicies;

/// <summary>
/// Replaces the old in-place UpdateEndOfServicePolicyCommand (P1 gap-analysis finding: policy versioning).
/// First test coverage this handler has ever had.
/// </summary>
public sealed class ReviseEndOfServicePolicyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _previousPolicyId;

    public ReviseEndOfServicePolicyCommandHandlerTests()
    {
        var policy = EndOfServicePolicy.Create(null, new DateOnly(2026, 1, 1), 21m);
        _fixture.DbContext.EndOfServicePolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _previousPolicyId = policy.Id;
    }

    private ReviseEndOfServicePolicyCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ProspectiveEffectiveDate_CreatesNewRowLeavingPreviousUntouched()
    {
        var result = await CreateHandler().Handle(new ReviseEndOfServicePolicyCommand(_previousPolicyId, new DateOnly(2026, 6, 1), 30m), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.NotEqual(_previousPolicyId, result.Value);

        var previous = _fixture.DbContext.EndOfServicePolicies.Single(p => p.Id == _previousPolicyId);
        Assert.Equal(21m, previous.DaysPerYear);

        var revision = _fixture.DbContext.EndOfServicePolicies.Single(p => p.Id == result.Value);
        Assert.Equal(30m, revision.DaysPerYear);
        Assert.Equal(new DateOnly(2026, 6, 1), revision.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseEndOfServicePolicyCommand(_previousPolicyId, new DateOnly(2026, 1, 1), 30m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("EndOfServicePolicy.EffectiveDateMustBeProspective", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPreviousPolicy_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseEndOfServicePolicyCommand(Guid.NewGuid(), new DateOnly(2026, 6, 1), 30m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("EndOfServicePolicy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
