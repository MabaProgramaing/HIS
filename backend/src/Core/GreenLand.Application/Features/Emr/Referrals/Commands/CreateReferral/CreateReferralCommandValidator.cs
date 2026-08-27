using FluentValidation;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;

public sealed class CreateReferralCommandValidator : AbstractValidator<CreateReferralCommand>
{
    public CreateReferralCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.Specialty).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.SupportingNotes).MaximumLength(2000);
    }
}
