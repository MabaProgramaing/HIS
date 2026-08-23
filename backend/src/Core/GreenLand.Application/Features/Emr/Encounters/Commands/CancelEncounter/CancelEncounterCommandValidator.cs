using FluentValidation;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CancelEncounter;

public sealed class CancelEncounterCommandValidator : AbstractValidator<CancelEncounterCommand>
{
    public CancelEncounterCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
