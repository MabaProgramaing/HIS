using FluentValidation;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.CreateJobDescription;

public sealed class CreateJobDescriptionCommandValidator : AbstractValidator<CreateJobDescriptionCommand>
{
    public CreateJobDescriptionCommandValidator()
    {
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.Purpose).NotEmpty().MaximumLength(2000);
    }
}
