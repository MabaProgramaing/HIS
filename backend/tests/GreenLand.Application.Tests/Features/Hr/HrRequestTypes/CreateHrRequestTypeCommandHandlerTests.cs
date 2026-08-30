using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.CreateHrRequestType;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.HrRequestTypes;

/// <summary>
/// P1 gap-analysis finding (spec §15.3): "Request Type Registry" -- HR should maintain domain definitions
/// for request types as real, admin-manageable reference data. First test coverage this handler has ever
/// had.
/// </summary>
public sealed class CreateHrRequestTypeCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateHrRequestTypeCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidRequest_CreatesActiveRequestType()
    {
        var command = new CreateHrRequestTypeCommand("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false, "استقالة", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var requestType = _fixture.DbContext.HrRequestTypes.Single(t => t.Id == result.Value);
        Assert.Equal("RESIGNATION", requestType.Code);
        Assert.True(requestType.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_Fails()
    {
        var command = new CreateHrRequestTypeCommand("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false, null, null);
        Assert.True((await CreateHandler().Handle(command, CancellationToken.None)).IsSuccess);

        var duplicate = new CreateHrRequestTypeCommand("resignation", "Resignation (again)", HrRequestInitiator.Employee, false, null, null);
        var result = await CreateHandler().Handle(duplicate, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("HrRequestType.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
