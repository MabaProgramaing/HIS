using GreenLand.Application.Features.Billing.AssetClasses.Commands.CreateAssetClass;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.AssetClasses;

public class CreateAssetClassCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;

    public CreateAssetClassCommandHandlerTests()
    {
        var category = AssetCategory.Create("IT", "IT Equipment");
        _fixture.DbContext.AssetCategories.Add(category);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateAssetClassCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidAssetClass_CreatesAssetClassUnderTheCategory()
    {
        var command = new CreateAssetClassCommand("LAPTOP", "Laptops", _categoryId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.AssetClasses.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("LAPTOP", entity.Code);
        Assert.Equal(_categoryId, entity.AssetCategoryId);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.AssetClasses.Add(AssetClass.Create("LAPTOP", "Laptops", _categoryId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAssetClassCommand("laptop", "Duplicate", _categoryId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AssetClass.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentCategory_FailsValidation()
    {
        var command = new CreateAssetClassCommand("LAPTOP", "Laptops", Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AssetClass.InvalidCategory", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InactiveCategory_FailsValidation()
    {
        var inactive = AssetCategory.Create("VEHICLES", "Vehicles");
        inactive.Deactivate();
        _fixture.DbContext.AssetCategories.Add(inactive);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAssetClassCommand("TRUCK", "Trucks", inactive.Id);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AssetClass.InvalidCategory", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
