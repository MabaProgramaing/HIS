using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.UpdateOnboardingTemplate;

public sealed class UpdateOnboardingTemplateCommandValidator : AbstractValidator<UpdateOnboardingTemplateCommand>
{
    public UpdateOnboardingTemplateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.EmployeeType).IsInEnum().When(x => x.EmployeeType is not null);

        RuleForEach(x => x.Tasks).ChildRules(task =>
        {
            task.RuleFor(t => t.TaskName).NotEmpty().MaximumLength(256);
            task.RuleFor(t => t.OwnerRole).NotEmpty().MaximumLength(128);
            task.RuleFor(t => t.DueDaysFromStart).GreaterThanOrEqualTo(0);
            task.RuleFor(t => t.RequiredEvidence).MaximumLength(512);
        });
    }
}
