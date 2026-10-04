using FluentValidation;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CompleteChecklistItem;

public sealed class CompleteChecklistItemCommandValidator : AbstractValidator<CompleteChecklistItemCommand>
{
    public CompleteChecklistItemCommandValidator()
    {
        RuleFor(x => x.ChecklistId).NotEmpty();
        RuleFor(x => x.TaskType).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
