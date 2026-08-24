using FluentValidation;

namespace GreenLand.Application.Features.Hr.JobFamilies.Commands.CreateJobFamily;

public sealed class CreateJobFamilyCommandValidator : AbstractValidator<CreateJobFamilyCommand>
{
    public CreateJobFamilyCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ArabicName).MaximumLength(300);
    }
}
