using GreenLand.Application.Features.Billing.AssetCategories.Commands.CreateAssetCategory;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.AssetCategories;

public class CreateAssetCategoryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateAssetCategoryCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidAssetCategory_CreatesAssetCategory()
    {
        var command = new CreateAssetCategoryCommand("IT", "IT Equipment");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.AssetCategories.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("IT", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.AssetCategories.Add(AssetCategory.Create("IT", "IT Equipment"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAssetCategoryCommand("it", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AssetCategory.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
