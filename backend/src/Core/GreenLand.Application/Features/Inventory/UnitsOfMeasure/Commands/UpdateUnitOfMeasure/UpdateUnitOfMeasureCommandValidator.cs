using FluentValidation;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;

public sealed class UpdateUnitOfMeasureCommandValidator : AbstractValidator<UpdateUnitOfMeasureCommand>
{
    public UpdateUnitOfMeasureCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(200);
    }
}
