using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;

namespace GreenLand.Application.Tests.Features.Inventory.UnitsOfMeasure;

public class UnitOfMeasureCommandValidatorTests
{
    private readonly CreateUnitOfMeasureCommandValidator _create = new();
    private readonly UpdateUnitOfMeasureCommandValidator _update = new();

    // Name and ArabicName columns are both varchar(100).

    [Fact]
    public void Create_ArabicNameOverColumnWidth_Fails()
    {
        Assert.False(_create.Validate(new CreateUnitOfMeasureCommand("EA", "Each", new string('م', 101))).IsValid);
    }

    [Fact]
    public void Create_NameAndArabicNameAtColumnWidth_Passes()
    {
        Assert.True(_create.Validate(
            new CreateUnitOfMeasureCommand("EA", new string('x', 100), new string('م', 100))).IsValid);
    }

    [Fact]
    public void Update_NameOverColumnWidth_Fails()
    {
        // Regression: this validator previously allowed 200 chars while the column is 100.
        Assert.False(_update.Validate(new UpdateUnitOfMeasureCommand(Guid.NewGuid(), new string('x', 101), null)).IsValid);
    }

    [Fact]
    public void Update_ArabicNameOverColumnWidth_Fails()
    {
        Assert.False(_update.Validate(new UpdateUnitOfMeasureCommand(Guid.NewGuid(), "Each", new string('م', 101))).IsValid);
    }
}
