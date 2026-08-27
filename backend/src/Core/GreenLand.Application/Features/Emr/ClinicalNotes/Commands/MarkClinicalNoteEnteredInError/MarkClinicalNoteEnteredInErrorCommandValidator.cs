using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.MarkClinicalNoteEnteredInError;

public sealed class MarkClinicalNoteEnteredInErrorCommandValidator : AbstractValidator<MarkClinicalNoteEnteredInErrorCommand>
{
    public MarkClinicalNoteEnteredInErrorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
