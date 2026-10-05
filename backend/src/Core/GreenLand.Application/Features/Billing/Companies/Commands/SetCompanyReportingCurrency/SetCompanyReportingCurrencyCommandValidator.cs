using FluentValidation;

namespace GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyReportingCurrency;

/// <summary>
/// A reporting currency is an ISO 4217 code or nothing (null clears it). The handler still checks the
/// code names an active currency; this names the field when the shape alone is wrong.
/// </summary>
public sealed class SetCompanyReportingCurrencyCommandValidator : AbstractValidator<SetCompanyReportingCurrencyCommand>
{
    public SetCompanyReportingCurrencyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CurrencyCode)
            .Must(code => code!.Trim().Length == 3)
            .WithMessage("A reporting currency is a three-letter ISO 4217 code.")
            .When(x => !string.IsNullOrWhiteSpace(x.CurrencyCode));
    }
}
