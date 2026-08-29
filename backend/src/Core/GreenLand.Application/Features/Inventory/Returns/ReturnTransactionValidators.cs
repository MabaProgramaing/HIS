using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Returns;

/// <summary>
/// Shape checks for the return commands, run by <c>ValidationBehavior</c> before the handler and
/// before any database work.
///
/// Deliberately limited to what nothing else checks: field lengths matching the column definitions,
/// required identifiers, and positive quantities. Whether the item exists is the handler's job, and
/// whether a return may be posted from its current status is the aggregate's.
/// </summary>
public sealed class CreateReturnCommandValidator : AbstractValidator<CreateReturnCommand>
{
    public CreateReturnCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);

        RuleFor(x => x.ReturnType).IsInEnum();
        RuleFor(x => x.Condition).IsInEnum();
        RuleFor(x => x.Disposition).IsInEnum().When(x => x.Disposition.HasValue);

        RuleFor(x => x.Reason).NotEmpty().MaximumLength(512);
        RuleFor(x => x.SourceDocumentReference).MaximumLength(64);
        RuleFor(x => x.EvidenceNote).MaximumLength(1024);
    }
}

public sealed class PostReturnCommandValidator : AbstractValidator<PostReturnCommand>
{
    public PostReturnCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class CancelReturnCommandValidator : AbstractValidator<CancelReturnCommand>
{
    public CancelReturnCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
