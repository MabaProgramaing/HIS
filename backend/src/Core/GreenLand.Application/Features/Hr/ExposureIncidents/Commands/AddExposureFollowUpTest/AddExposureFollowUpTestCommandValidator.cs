using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.AddExposureFollowUpTest;

public sealed class AddExposureFollowUpTestCommandValidator : AbstractValidator<AddExposureFollowUpTestCommand>
{
    public AddExposureFollowUpTestCommandValidator()
    {
        RuleFor(x => x.ExposureIncidentId).NotEmpty();
        RuleFor(x => x.TestType).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
