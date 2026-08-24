using FluentValidation;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.DeclineReferral;

public sealed class DeclineReferralCommandValidator : AbstractValidator<DeclineReferralCommand>
{
    public DeclineReferralCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
