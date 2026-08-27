using FluentValidation;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;

public sealed class CreateReferralCommandValidator : AbstractValidator<CreateReferralCommand>
{
    public CreateReferralCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.Specialty).NotEmpty().When(x => x.SpecialtyItemId is null)
            .WithMessage("Either a specialty reference or a specialty is required.");
        RuleFor(x => x.Specialty).MaximumLength(200);
        RuleFor(x => x.Reason).NotEmpty().When(x => x.ReasonItemId is null)
            .WithMessage("Either a reason reference or a reason is required.");
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.SupportingNotes).MaximumLength(2000);
    }
}
