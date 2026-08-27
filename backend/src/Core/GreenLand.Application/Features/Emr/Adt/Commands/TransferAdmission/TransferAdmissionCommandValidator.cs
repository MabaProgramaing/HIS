using FluentValidation;

namespace GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;

public sealed class TransferAdmissionCommandValidator : AbstractValidator<TransferAdmissionCommand>
{
    public TransferAdmissionCommandValidator()
    {
        RuleFor(x => x.AdmissionId).NotEmpty();
        RuleFor(x => x)
            .Must(x => (x.ToBedId is not null) ^ (x.ToProviderId is not null))
            .WithMessage("Exactly one of a target bed or a target provider is required.");
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
