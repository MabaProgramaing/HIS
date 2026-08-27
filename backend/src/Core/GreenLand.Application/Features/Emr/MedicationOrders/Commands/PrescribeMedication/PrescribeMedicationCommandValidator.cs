using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;

public sealed class PrescribeMedicationCommandValidator : AbstractValidator<PrescribeMedicationCommand>
{
    public PrescribeMedicationCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        // Structured prescribing (policy §11): the catalog reference is the primary path; a bare
        // name remains accepted only for legacy/API callers.
        RuleFor(x => x.MedicationName).NotEmpty().MaximumLength(300).When(x => x.MedicationDefinitionId is null)
            .WithMessage("Either a medication reference or a medication name is required.");
        RuleFor(x => x.MedicationName).MaximumLength(300);
        RuleFor(x => x.DoseValue).GreaterThan(0).When(x => x.DoseValue is not null);
        RuleFor(x => x.DurationDays).GreaterThan(0).When(x => x.DurationDays is not null);
        RuleFor(x => x.Dose).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Route).IsInEnum();
        RuleFor(x => x.Frequency).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Instructions).MaximumLength(2000);
    }
}
