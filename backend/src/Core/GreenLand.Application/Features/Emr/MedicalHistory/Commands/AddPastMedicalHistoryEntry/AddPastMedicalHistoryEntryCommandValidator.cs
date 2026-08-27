using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddPastMedicalHistoryEntry;

public sealed class AddPastMedicalHistoryEntryCommandValidator : AbstractValidator<AddPastMedicalHistoryEntryCommand>
{
    public AddPastMedicalHistoryEntryCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Condition).NotEmpty().When(x => x.DiagnosisDefinitionId is null)
            .WithMessage("Either a diagnosis reference or a condition is required.");
        RuleFor(x => x.Condition).MaximumLength(300);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
