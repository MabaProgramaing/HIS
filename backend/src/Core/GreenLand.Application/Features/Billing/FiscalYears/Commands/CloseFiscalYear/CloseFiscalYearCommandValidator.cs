using FluentValidation;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;

public sealed class CloseFiscalYearCommandValidator : AbstractValidator<CloseFiscalYearCommand>
{
    public CloseFiscalYearCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RetainedEarningsAccountId).NotEmpty();
    }
}
