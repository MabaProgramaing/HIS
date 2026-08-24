using FluentValidation;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.CreateCallBackEvent;

public sealed class CreateCallBackEventCommandValidator : AbstractValidator<CreateCallBackEventCommand>
{
    public CreateCallBackEventCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.CalledByEmployeeId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
