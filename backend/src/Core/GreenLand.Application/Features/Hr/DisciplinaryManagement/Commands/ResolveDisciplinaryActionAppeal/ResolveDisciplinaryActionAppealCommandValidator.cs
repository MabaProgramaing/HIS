using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ResolveDisciplinaryActionAppeal;

public sealed class ResolveDisciplinaryActionAppealCommandValidator : AbstractValidator<ResolveDisciplinaryActionAppealCommand>
{
    public ResolveDisciplinaryActionAppealCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
