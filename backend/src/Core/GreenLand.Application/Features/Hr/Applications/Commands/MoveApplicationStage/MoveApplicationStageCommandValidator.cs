using FluentValidation;

namespace GreenLand.Application.Features.Hr.Applications.Commands.MoveApplicationStage;

public sealed class MoveApplicationStageCommandValidator : AbstractValidator<MoveApplicationStageCommand>
{
    public MoveApplicationStageCommandValidator()
    {
        RuleFor(x => x.ApplicationId).NotEmpty();
        RuleFor(x => x.Stage).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
