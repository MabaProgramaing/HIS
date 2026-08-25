using FluentValidation;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.CreateCalibrationSession;

public sealed class CreateCalibrationSessionCommandValidator : AbstractValidator<CreateCalibrationSessionCommand>
{
    public CreateCalibrationSessionCommandValidator()
    {
        RuleFor(x => x.CycleId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CalibratorId).NotEmpty();
    }
}
