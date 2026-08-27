using FluentValidation;

namespace GreenLand.Application.Features.Hr.Assets.Commands.RecordAssetReturn;

public sealed class RecordAssetReturnCommandValidator : AbstractValidator<RecordAssetReturnCommand>
{
    public RecordAssetReturnCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReturnCondition).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
