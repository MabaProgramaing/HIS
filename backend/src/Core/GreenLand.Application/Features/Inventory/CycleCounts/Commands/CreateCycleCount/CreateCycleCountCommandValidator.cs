using FluentValidation;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;

public sealed class CreateCycleCountCommandValidator : AbstractValidator<CreateCycleCountCommand>
{
    public CreateCycleCountCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);

        RuleForEach(x => x.ItemIds).NotEmpty().When(x => x.ItemIds is not null);
    }
}
