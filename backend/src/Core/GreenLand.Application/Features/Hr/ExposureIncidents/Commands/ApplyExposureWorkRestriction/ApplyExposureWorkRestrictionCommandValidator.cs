using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ApplyExposureWorkRestriction;

public sealed class ApplyExposureWorkRestrictionCommandValidator : AbstractValidator<ApplyExposureWorkRestrictionCommand>
{
    public ApplyExposureWorkRestrictionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Details).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.EndDate)
            .Must((command, endDate) => endDate is null || endDate >= command.StartDate)
            .WithMessage("Restriction end date cannot be before the start date.");
    }
}
