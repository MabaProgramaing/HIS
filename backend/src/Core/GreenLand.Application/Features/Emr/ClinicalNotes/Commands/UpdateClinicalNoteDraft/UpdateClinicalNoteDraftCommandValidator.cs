using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.UpdateClinicalNoteDraft;

public sealed class UpdateClinicalNoteDraftCommandValidator : AbstractValidator<UpdateClinicalNoteDraftCommand>
{
    public UpdateClinicalNoteDraftCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NoteText).NotEmpty();
    }
}
