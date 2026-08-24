using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.OverrideClinicalAlert;

public sealed class OverrideClinicalAlertCommandValidator : AbstractValidator<OverrideClinicalAlertCommand>
{
    public OverrideClinicalAlertCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
