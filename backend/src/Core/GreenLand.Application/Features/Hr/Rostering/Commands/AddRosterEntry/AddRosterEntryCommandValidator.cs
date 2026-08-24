using FluentValidation;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.AddRosterEntry;

public sealed class AddRosterEntryCommandValidator : AbstractValidator<AddRosterEntryCommand>
{
    public AddRosterEntryCommandValidator()
    {
        RuleFor(x => x.RosterPeriodId).NotEmpty();
        RuleFor(x => x.ShiftId).NotEmpty();
        RuleFor(x => x.EntryDate).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}
