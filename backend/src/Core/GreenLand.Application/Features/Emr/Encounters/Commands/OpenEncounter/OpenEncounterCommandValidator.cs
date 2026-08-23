using FluentValidation;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;

public sealed class OpenEncounterCommandValidator : AbstractValidator<OpenEncounterCommand>
{
    public OpenEncounterCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterType).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Facility).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ChiefComplaint).MaximumLength(1000);
        RuleFor(x => x.Department).MaximumLength(200);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}
