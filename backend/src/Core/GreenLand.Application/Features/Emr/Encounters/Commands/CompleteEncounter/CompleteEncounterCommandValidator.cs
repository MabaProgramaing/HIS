using FluentValidation;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;

public sealed class CompleteEncounterCommandValidator : AbstractValidator<CompleteEncounterCommand>
{
    public CompleteEncounterCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DispositionNotes).MaximumLength(1000);
    }
}
