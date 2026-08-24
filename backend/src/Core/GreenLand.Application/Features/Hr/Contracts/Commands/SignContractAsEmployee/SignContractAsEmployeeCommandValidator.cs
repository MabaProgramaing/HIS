using FluentValidation;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsEmployee;

public sealed class SignContractAsEmployeeCommandValidator : AbstractValidator<SignContractAsEmployeeCommand>
{
    public SignContractAsEmployeeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SignedBy).NotEmpty().MaximumLength(256);
    }
}
