using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsuranceProvider;

public sealed class UpdateInsuranceProviderCommandValidator : AbstractValidator<UpdateInsuranceProviderCommand>
{
    public UpdateInsuranceProviderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
    }
}
