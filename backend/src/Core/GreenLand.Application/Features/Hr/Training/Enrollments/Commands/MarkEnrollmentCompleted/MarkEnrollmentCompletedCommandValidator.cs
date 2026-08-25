using FluentValidation;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentCompleted;

public sealed class MarkEnrollmentCompletedCommandValidator : AbstractValidator<MarkEnrollmentCompletedCommand>
{
    public MarkEnrollmentCompletedCommandValidator()
    {
        RuleFor(x => x.Score).InclusiveBetween(0, 100).When(x => x.Score is not null);
        RuleFor(x => x.CertificateReference).MaximumLength(200);
    }
}
