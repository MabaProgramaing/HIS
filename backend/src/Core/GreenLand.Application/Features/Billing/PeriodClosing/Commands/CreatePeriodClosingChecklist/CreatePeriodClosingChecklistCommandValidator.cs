using FluentValidation;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CreatePeriodClosingChecklist;

public sealed class CreatePeriodClosingChecklistCommandValidator : AbstractValidator<CreatePeriodClosingChecklistCommand>
{
    public CreatePeriodClosingChecklistCommandValidator()
    {
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
