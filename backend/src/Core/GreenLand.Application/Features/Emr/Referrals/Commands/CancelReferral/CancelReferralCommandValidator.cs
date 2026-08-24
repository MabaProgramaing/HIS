using FluentValidation;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CancelReferral;

public sealed class CancelReferralCommandValidator : AbstractValidator<CancelReferralCommand>
{
    public CancelReferralCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
