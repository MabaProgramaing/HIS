using FluentValidation;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.AddDevelopmentActivity;

public sealed class AddDevelopmentActivityCommandValidator : AbstractValidator<AddDevelopmentActivityCommand>
{
    public AddDevelopmentActivityCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.TrainingCourseId).NotEmpty().When(x => x.TrainingCourseId is not null);
    }
}
