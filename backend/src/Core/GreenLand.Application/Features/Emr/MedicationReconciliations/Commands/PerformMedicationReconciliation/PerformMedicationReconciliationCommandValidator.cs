using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.Commands.PerformMedicationReconciliation;

public sealed class PerformMedicationReconciliationCommandValidator : AbstractValidator<PerformMedicationReconciliationCommand>
{
    public PerformMedicationReconciliationCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.MedicationOrderId).NotEmpty();
        RuleFor(x => x.TransitionType).IsInEnum();
        RuleFor(x => x.Classification).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
