using GreenLand.Application.Features.Billing.SalesChannels.Commands.CreateSalesChannel;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesChannels;

public class CreateSalesChannelCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateSalesChannelCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidSalesChannel_CreatesSalesChannel()
    {
        var command = new CreateSalesChannelCommand("SC1", "Online");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.SalesChannels.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("SC1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.SalesChannels.Add(SalesChannel.Create("SC1", "Online"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateSalesChannelCommand("sc1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesChannel.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
