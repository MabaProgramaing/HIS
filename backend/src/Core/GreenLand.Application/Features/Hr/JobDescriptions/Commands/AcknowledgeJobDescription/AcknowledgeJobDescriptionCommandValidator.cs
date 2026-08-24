using FluentValidation;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.AcknowledgeJobDescription;

public sealed class AcknowledgeJobDescriptionCommandValidator : AbstractValidator<AcknowledgeJobDescriptionCommand>
{
    public AcknowledgeJobDescriptionCommandValidator()
    {
        RuleFor(x => x.JobDescriptionId).NotEmpty();
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.SignedBy).NotEmpty().MaximumLength(256);
    }
}
