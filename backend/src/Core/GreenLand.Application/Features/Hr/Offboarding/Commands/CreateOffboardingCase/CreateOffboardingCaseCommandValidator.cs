using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;

public sealed class CreateOffboardingCaseCommandValidator : AbstractValidator<CreateOffboardingCaseCommand>
{
    public CreateOffboardingCaseCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.InitiatedBy).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LastWorkingDate).GreaterThanOrEqualTo(x => x.NoticeDate)
            .WithMessage("Last working date cannot be before the notice date.");
    }
}
