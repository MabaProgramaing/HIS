using FluentValidation;

namespace GreenLand.Application.Features.Emr.OrderSets.Commands;

public sealed class CreateOrderSetDraftCommandValidator : AbstractValidator<CreateOrderSetDraftCommand>
{
    public CreateOrderSetDraftCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.Specialty).MaximumLength(200);
        RuleFor(x => x.Indication).MaximumLength(500);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class UpdateOrderSetDraftCommandValidator : AbstractValidator<UpdateOrderSetDraftCommand>
{
    public UpdateOrderSetDraftCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.Specialty).MaximumLength(200);
        RuleFor(x => x.Indication).MaximumLength(500);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class AddOrderSetItemCommandValidator : AbstractValidator<AddOrderSetItemCommand>
{
    public AddOrderSetItemCommandValidator()
    {
        RuleFor(x => x.OrderSetId).NotEmpty();
        RuleFor(x => x.OrderType).IsInEnum();
        RuleFor(x => x.DefaultPriority).IsInEnum();
        RuleFor(x => x.OrderableName).MaximumLength(300);
        RuleFor(x => x.DefaultInstructions).MaximumLength(1000);
    }
}

public sealed class AddOrderFavouriteCommandValidator : AbstractValidator<AddOrderFavouriteCommand>
{
    public AddOrderFavouriteCommandValidator()
    {
        RuleFor(x => x.OrderType).IsInEnum();
        RuleFor(x => x.DefaultPriority).IsInEnum();
        RuleFor(x => x.OrderableName).MaximumLength(300);
        RuleFor(x => x.DefaultInstructions).MaximumLength(1000);
    }
}
