using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.AmendClinicalNote;

public sealed class AmendClinicalNoteCommandValidator : AbstractValidator<AmendClinicalNoteCommand>
{
    public AmendClinicalNoteCommandValidator()
    {
        RuleFor(x => x.ClinicalNoteId).NotEmpty();
        RuleFor(x => x.AmendmentType).IsInEnum();
        RuleFor(x => x.AmendedText).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
