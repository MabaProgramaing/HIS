using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;

public sealed class CreateClinicalNoteTemplateCommandValidator : AbstractValidator<CreateClinicalNoteTemplateCommand>
{
    public CreateClinicalNoteTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NoteType).IsInEnum();
        RuleFor(x => x.Specialty).MaximumLength(100);
        RuleFor(x => x.Department).MaximumLength(100);
    }
}
