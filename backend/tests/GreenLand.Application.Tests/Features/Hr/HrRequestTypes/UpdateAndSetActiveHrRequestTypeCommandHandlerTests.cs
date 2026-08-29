using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.SetHrRequestTypeActive;
using GreenLand.Application.Features.Hr.HrRequestTypes.Commands.UpdateHrRequestType;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.HrRequestTypes;

public sealed class UpdateAndSetActiveHrRequestTypeCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _requestTypeId;

    public UpdateAndSetActiveHrRequestTypeCommandHandlerTests()
    {
        var requestType = HrRequestType.Create("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false);
        _fixture.DbContext.HrRequestTypes.Add(requestType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _requestTypeId = requestType.Id;
    }

    [Fact]
    public async Task UpdateHandle_ValidRequest_UpdatesFields()
    {
        var handler = new UpdateHrRequestTypeCommandHandler(_fixture.UnitOfWork);
        var command = new UpdateHrRequestTypeCommand(_requestTypeId, "Resignation Request", HrRequestInitiator.Manager, true, "طلب استقالة", "desc");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.HrRequestTypes.Single(t => t.Id == _requestTypeId);
        Assert.Equal("Resignation Request", reloaded.Name);
        Assert.Equal(HrRequestInitiator.Manager, reloaded.AllowedInitiator);
        Assert.True(reloaded.RequiresAttachment);
    }

    [Fact]
    public async Task UpdateHandle_NonExistent_Fails()
    {
        var handler = new UpdateHrRequestTypeCommandHandler(_fixture.UnitOfWork);
        var command = new UpdateHrRequestTypeCommand(Guid.NewGuid(), "X", HrRequestInitiator.Employee, false, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("HrRequestType.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task SetActiveHandle_Deactivate_SetsIsActiveFalse()
    {
        var handler = new SetHrRequestTypeActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetHrRequestTypeActiveCommand(_requestTypeId, false), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.HrRequestTypes.Single(t => t.Id == _requestTypeId);
        Assert.False(reloaded.IsActive);
    }

    public void Dispose() => _fixture.Dispose();
}
