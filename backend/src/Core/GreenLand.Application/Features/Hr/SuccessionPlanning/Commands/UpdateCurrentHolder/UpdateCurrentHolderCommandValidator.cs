using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateCurrentHolder;

public sealed class UpdateCurrentHolderCommandValidator : AbstractValidator<UpdateCurrentHolderCommand>
{
    public UpdateCurrentHolderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CurrentHolderEmployeeId).NotEmpty().When(x => x.CurrentHolderEmployeeId is not null);
    }
}
