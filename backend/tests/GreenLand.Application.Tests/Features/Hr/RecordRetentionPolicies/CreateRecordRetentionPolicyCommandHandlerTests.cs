using GreenLand.Application.Features.Hr.RecordRetentionPolicies.Commands.CreateRecordRetentionPolicy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.RecordRetentionPolicies;

/// <summary>First test coverage for the retention-policy Create handler (spec §52).</summary>
public sealed class CreateRecordRetentionPolicyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public CreateRecordRetentionPolicyCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    private CreateRecordRetentionPolicyCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCompanyWidePolicy_Succeeds()
    {
        var result = await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 7), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var policy = _fixture.DbContext.RecordRetentionPolicies.Single(p => p.Id == result.Value);
        Assert.Equal(7, policy.RetentionYears);
        Assert.True(policy.IsActive);
    }

    [Fact]
    public async Task Handle_NonExistentFacility_Fails()
    {
        var result = await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, Guid.NewGuid(), new DateOnly(2026, 1, 1), 7), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("RecordRetentionPolicy.InvalidFacility", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateActivePolicyForSameCategoryAndScope_Fails()
    {
        await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 7), CancellationToken.None);

        var result = await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 2, 1), 10), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("RecordRetentionPolicy.AlreadyExists", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SameCategoryDifferentScope_Succeeds()
    {
        await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 7), CancellationToken.None);

        var result = await CreateHandler().Handle(
            new CreateRecordRetentionPolicyCommand(RecordRetentionCategory.EmployeeFile, _facilityId, new DateOnly(2026, 1, 1), 10), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
