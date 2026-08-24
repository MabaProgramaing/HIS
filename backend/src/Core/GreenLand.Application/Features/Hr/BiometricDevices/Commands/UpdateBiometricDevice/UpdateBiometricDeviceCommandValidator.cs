using FluentValidation;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.UpdateBiometricDevice;

public sealed class UpdateBiometricDeviceCommandValidator : AbstractValidator<UpdateBiometricDeviceCommand>
{
    public UpdateBiometricDeviceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.VendorName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IpAddress).MaximumLength(64);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}
