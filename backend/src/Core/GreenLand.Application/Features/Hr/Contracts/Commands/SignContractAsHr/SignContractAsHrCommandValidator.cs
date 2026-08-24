using FluentValidation;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsHr;

public sealed class SignContractAsHrCommandValidator : AbstractValidator<SignContractAsHrCommand>
{
    public SignContractAsHrCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SignedBy).NotEmpty().MaximumLength(256);
    }
}
