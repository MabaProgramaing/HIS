using FluentValidation;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.CreatePettyCashFund;

public sealed class CreatePettyCashFundCommandValidator : AbstractValidator<CreatePettyCashFundCommand>
{
    public CreatePettyCashFundCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CustodianName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.FundAccountId).NotEmpty();
        RuleFor(x => x.ImprestAmount).GreaterThanOrEqualTo(0m);
    }
}
