using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceCardNumber;

public sealed class SetInsuranceCardNumberCommandValidator : AbstractValidator<SetInsuranceCardNumberCommand>
{
    public SetInsuranceCardNumberCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CardNumber).NotEmpty().MaximumLength(100);
    }
}
