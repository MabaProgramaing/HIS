using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.CreateCourse;

public sealed class CreateCourseCommandValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DurationHours).GreaterThanOrEqualTo(0).When(x => x.DurationHours is not null);
        RuleFor(x => x.ValidityMonths).GreaterThan(0).When(x => x.ValidityMonths is not null);
    }
}
