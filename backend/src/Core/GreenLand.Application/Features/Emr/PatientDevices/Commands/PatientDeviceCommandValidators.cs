using FluentValidation;

namespace GreenLand.Application.Features.Emr.PatientDevices.Commands;

public sealed class RecordPatientDeviceCommandValidator : AbstractValidator<RecordPatientDeviceCommand>
{
    public RecordPatientDeviceCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.DeviceTypeName).NotEmpty().When(x => x.DeviceTypeItemId is null)
            .WithMessage("Either a device-type reference or a device type is required.");
        RuleFor(x => x.DeviceTypeName).MaximumLength(300);
        RuleFor(x => x.Manufacturer).MaximumLength(200);
        RuleFor(x => x.Model).MaximumLength(200);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.LotNumber).MaximumLength(100);
        RuleFor(x => x.ImplantLocation).MaximumLength(300);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordDeviceRemovalCommandValidator : AbstractValidator<RecordDeviceRemovalCommand>
{
    public RecordDeviceRemovalCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
