using FluentValidation;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.TransferEncounter;

public sealed class TransferEncounterCommandValidator : AbstractValidator<TransferEncounterCommand>
{
    public TransferEncounterCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Department).MaximumLength(200);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}
