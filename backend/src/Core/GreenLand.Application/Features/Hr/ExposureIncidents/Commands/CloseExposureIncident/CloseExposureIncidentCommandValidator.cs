using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.CloseExposureIncident;

public sealed class CloseExposureIncidentCommandValidator : AbstractValidator<CloseExposureIncidentCommand>
{
    public CloseExposureIncidentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ClosureNotes).MaximumLength(2000);
    }
}
