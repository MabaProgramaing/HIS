using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AddDisciplinaryAction;

public sealed class AddDisciplinaryActionCommandValidator : AbstractValidator<AddDisciplinaryActionCommand>
{
    public AddDisciplinaryActionCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);

        When(x => x.ActionType == DisciplinaryActionType.Suspension, () =>
        {
            RuleFor(x => x.SuspensionStartDate).NotNull().WithMessage("A suspension action requires a start date.");
            RuleFor(x => x.SuspensionEndDate).NotNull().WithMessage("A suspension action requires an end date.");
            RuleFor(x => x.SuspensionEndDate)
                .GreaterThanOrEqualTo(x => x.SuspensionStartDate!.Value)
                .When(x => x.SuspensionStartDate is not null && x.SuspensionEndDate is not null)
                .WithMessage("Suspension end date cannot be before the start date.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.SuspensionStartDate).Null().WithMessage("Suspension dates only apply to a Suspension action.");
            RuleFor(x => x.SuspensionEndDate).Null().WithMessage("Suspension dates only apply to a Suspension action.");
        });
    }
}
