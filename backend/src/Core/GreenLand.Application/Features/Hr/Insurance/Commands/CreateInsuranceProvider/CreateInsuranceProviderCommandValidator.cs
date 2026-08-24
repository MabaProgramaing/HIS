using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceProvider;

public sealed class CreateInsuranceProviderCommandValidator : AbstractValidator<CreateInsuranceProviderCommand>
{
    public CreateInsuranceProviderCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
    }
}
