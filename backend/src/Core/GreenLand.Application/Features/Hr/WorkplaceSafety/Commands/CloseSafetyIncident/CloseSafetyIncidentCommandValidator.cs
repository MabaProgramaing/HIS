using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.CloseSafetyIncident;

public sealed class CloseSafetyIncidentCommandValidator : AbstractValidator<CloseSafetyIncidentCommand>
{
    public CloseSafetyIncidentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ClosureNotes).MaximumLength(2000);
    }
}
