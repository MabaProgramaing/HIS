using FluentValidation;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.CreateBiometricDevice;

public sealed class CreateBiometricDeviceCommandValidator : AbstractValidator<CreateBiometricDeviceCommand>
{
    public CreateBiometricDeviceCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.DeviceSerial).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.VendorName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IpAddress).MaximumLength(64);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}
