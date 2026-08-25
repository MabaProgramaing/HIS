using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentFailed;

public sealed class MarkEnrollmentFailedCommandValidator : AbstractValidator<MarkEnrollmentFailedCommand>
{
    public MarkEnrollmentFailedCommandValidator()
    {
        RuleFor(x => x.Score).InclusiveBetween(0, 100).When(x => x.Score is not null);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}
