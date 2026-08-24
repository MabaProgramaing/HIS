using FluentValidation;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CompleteReferral;

public sealed class CompleteReferralCommandValidator : AbstractValidator<CompleteReferralCommand>
{
    public CompleteReferralCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(2000);
    }
}
