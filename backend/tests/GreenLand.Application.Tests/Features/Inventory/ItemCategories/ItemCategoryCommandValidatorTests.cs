using GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;
using GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemCategories;

public class ItemCategoryCommandValidatorTests
{
    private readonly CreateItemCategoryCommandValidator _create = new();
    private readonly UpdateItemCategoryCommandValidator _update = new();

    [Fact]
    public void Create_ArabicNameOverColumnWidth_Fails()
    {
        // ArabicName column is varchar(200); the validator must reject before the DB truncates.
        var command = new CreateItemCategoryCommand("CAT", "Category", new string('م', 201));

        Assert.False(_create.Validate(command).IsValid);
    }

    [Fact]
    public void Create_ArabicNameAtColumnWidth_Passes()
    {
        var command = new CreateItemCategoryCommand("CAT", "Category", new string('م', 200));

        Assert.True(_create.Validate(command).IsValid);
    }

    [Fact]
    public void Update_ArabicNameOverColumnWidth_Fails()
    {
        var command = new UpdateItemCategoryCommand(Guid.NewGuid(), "Category", new string('م', 201));

        Assert.False(_update.Validate(command).IsValid);
    }
}
