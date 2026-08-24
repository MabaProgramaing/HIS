using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ClearExposureForDuty;

public sealed class ClearExposureForDutyCommandValidator : AbstractValidator<ClearExposureForDutyCommand>
{
    public ClearExposureForDutyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ClearedBy).NotEmpty().MaximumLength(200);
    }
}
