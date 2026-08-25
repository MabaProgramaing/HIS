using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RejectDisciplinaryActionByHr;

public sealed class RejectDisciplinaryActionByHrCommandValidator : AbstractValidator<RejectDisciplinaryActionByHrCommand>
{
    public RejectDisciplinaryActionByHrCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
