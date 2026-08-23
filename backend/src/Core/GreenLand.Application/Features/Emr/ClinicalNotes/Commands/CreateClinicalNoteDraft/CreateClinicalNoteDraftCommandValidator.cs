using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CreateClinicalNoteDraft;

public sealed class CreateClinicalNoteDraftCommandValidator : AbstractValidator<CreateClinicalNoteDraftCommand>
{
    public CreateClinicalNoteDraftCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.NoteType).IsInEnum();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NoteText).NotEmpty();
    }
}
