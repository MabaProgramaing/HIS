using GreenLand.Application.Features.Hr.HrRequestTypes.Queries.ListHrRequestTypes;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.HrRequestTypes;

public sealed class ListHrRequestTypesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListHrRequestTypesQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_DefaultsToActiveOnly()
    {
        var active = HrRequestType.Create("LEAVE", "Leave", HrRequestInitiator.Employee, false);
        var inactive = HrRequestType.Create("OTHER", "Other", HrRequestInitiator.Employee, false);
        inactive.Deactivate();

        _fixture.DbContext.AddRange(active, inactive);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListHrRequestTypesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value);
        Assert.Equal("LEAVE", result.Value[0].Code);
    }

    [Fact]
    public async Task Handle_IncludeInactive_ReturnsBoth()
    {
        var active = HrRequestType.Create("LEAVE", "Leave", HrRequestInitiator.Employee, false);
        var inactive = HrRequestType.Create("OTHER", "Other", HrRequestInitiator.Employee, false);
        inactive.Deactivate();

        _fixture.DbContext.AddRange(active, inactive);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListHrRequestTypesQuery(IncludeInactive: true), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(2, result.Value.Count);
    }

    public void Dispose() => _fixture.Dispose();
}
