using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.LiftExposureWorkRestriction;

public sealed class LiftExposureWorkRestrictionCommandValidator : AbstractValidator<LiftExposureWorkRestrictionCommand>
{
    public LiftExposureWorkRestrictionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
