using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AddGrievanceInvestigationNote;

public sealed class AddGrievanceInvestigationNoteCommandValidator : AbstractValidator<AddGrievanceInvestigationNoteCommand>
{
    public AddGrievanceInvestigationNoteCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.RecordedBy).NotEmpty().MaximumLength(256);
    }
}
