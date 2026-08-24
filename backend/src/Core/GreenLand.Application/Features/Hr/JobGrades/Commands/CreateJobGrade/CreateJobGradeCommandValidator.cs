using FluentValidation;

namespace GreenLand.Application.Features.Hr.JobGrades.Commands.CreateJobGrade;

public sealed class CreateJobGradeCommandValidator : AbstractValidator<CreateJobGradeCommand>
{
    public CreateJobGradeCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ArabicName).MaximumLength(300);
    }
}
