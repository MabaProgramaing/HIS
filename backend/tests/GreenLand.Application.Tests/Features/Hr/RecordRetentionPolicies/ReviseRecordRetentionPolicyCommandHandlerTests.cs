using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.ReviseRecordRetentionPolicy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.RecordRetentionPolicies;

public sealed class ReviseRecordRetentionPolicyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _previousPolicyId;

    public ReviseRecordRetentionPolicyCommandHandlerTests()
    {
        var policy = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 7);
        _fixture.DbContext.RecordRetentionPolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _previousPolicyId = policy.Id;
    }

    private ReviseRecordRetentionPolicyCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ProspectiveEffectiveDate_CreatesNewRowLeavingPreviousUntouched()
    {
        var result = await CreateHandler().Handle(new ReviseRecordRetentionPolicyCommand(_previousPolicyId, new DateOnly(2026, 6, 1), 10), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.NotEqual(_previousPolicyId, result.Value);

        var previous = _fixture.DbContext.RecordRetentionPolicies.Single(p => p.Id == _previousPolicyId);
        Assert.Equal(7, previous.RetentionYears);

        var revision = _fixture.DbContext.RecordRetentionPolicies.Single(p => p.Id == result.Value);
        Assert.Equal(10, revision.RetentionYears);
        Assert.Equal(new DateOnly(2026, 6, 1), revision.EffectiveFrom);
        Assert.Equal(RecordRetentionCategory.EmployeeFile, revision.Category);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseRecordRetentionPolicyCommand(_previousPolicyId, new DateOnly(2026, 1, 1), 10), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("RecordRetentionPolicy.EffectiveDateMustBeProspective", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPreviousPolicy_Fails()
    {
        var result = await CreateHandler().Handle(new ReviseRecordRetentionPolicyCommand(Guid.NewGuid(), new DateOnly(2026, 6, 1), 10), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("RecordRetentionPolicy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
