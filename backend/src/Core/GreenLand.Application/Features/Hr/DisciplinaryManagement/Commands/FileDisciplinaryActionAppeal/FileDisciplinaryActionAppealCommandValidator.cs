using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.FileDisciplinaryActionAppeal;

public sealed class FileDisciplinaryActionAppealCommandValidator : AbstractValidator<FileDisciplinaryActionAppealCommand>
{
    public FileDisciplinaryActionAppealCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
