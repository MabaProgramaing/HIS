using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offers.Commands.CreateOffer;

public sealed class CreateOfferCommandValidator : AbstractValidator<CreateOfferCommand>
{
    public CreateOfferCommandValidator()
    {
        RuleFor(x => x.ApplicationId).NotEmpty();
        RuleFor(x => x.PositionId).NotEmpty();
        RuleFor(x => x.ContractType).IsInEnum();
        RuleFor(x => x.Salary).GreaterThan(0);
        RuleFor(x => x.AllowancesTotal).GreaterThanOrEqualTo(0).When(x => x.AllowancesTotal is not null);
        RuleFor(x => x.ProbationMonths).GreaterThanOrEqualTo(0).When(x => x.ProbationMonths is not null);
        RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.JoiningDate).When(x => x.ExpiryDate is not null);
        RuleFor(x => x.BenefitsSummary).MaximumLength(2000);
        RuleFor(x => x.Conditions).MaximumLength(4000);
    }
}
