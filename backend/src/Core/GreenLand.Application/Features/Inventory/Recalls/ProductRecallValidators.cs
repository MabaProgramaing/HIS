using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Recalls;

/// <summary>
/// Shape checks for the recall commands. The notice text is generous at 4000 characters because a
/// manufacturer's notice really is that long; it is still bounded, so a paste of an entire PDF
/// fails as a 400 rather than a 500.
/// </summary>
public sealed class CreateProductRecallCommandValidator : AbstractValidator<CreateProductRecallCommand>
{
    public CreateProductRecallCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Classification).IsInEnum();

        RuleFor(x => x.Reason).NotEmpty().MaximumLength(512);
        RuleFor(x => x.ExternalReference).MaximumLength(128);
        RuleFor(x => x.NoticeText).MaximumLength(4000);
    }
}

public sealed class ActivateProductRecallCommandValidator : AbstractValidator<ActivateProductRecallCommand>
{
    public ActivateProductRecallCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        // An empty list means "every lot of the item", which is meaningful. A list containing an
        // empty GUID is a caller bug and would silently match nothing.
        RuleForEach(x => x.StockLotIds).NotEmpty().When(x => x.StockLotIds is not null);
    }
}

public sealed class CloseProductRecallCommandValidator : AbstractValidator<CloseProductRecallCommand>
{
    public CloseProductRecallCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ClosureNote).MaximumLength(1024);
    }
}

public sealed class CancelProductRecallCommandValidator : AbstractValidator<CancelProductRecallCommand>
{
    public CancelProductRecallCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
