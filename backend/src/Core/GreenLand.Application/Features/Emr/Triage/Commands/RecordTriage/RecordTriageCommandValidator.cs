using FluentValidation;

namespace GreenLand.Application.Features.Emr.Triage.Commands.RecordTriage;

public sealed class RecordTriageCommandValidator : AbstractValidator<RecordTriageCommand>
{
    public RecordTriageCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.AcuityLevel).InclusiveBetween(1, 5);
        RuleFor(x => x.PresentingComplaint).NotEmpty().When(x => x.PresentingComplaintItemId is null)
            .WithMessage("Either a complaint reference or a presenting complaint is required.");
        RuleFor(x => x.PresentingComplaint).MaximumLength(500);
        RuleFor(x => x.PainScore).InclusiveBetween(0, 10).When(x => x.PainScore is not null);
        RuleFor(x => x.ConsciousnessLevel).MaximumLength(200);
        RuleFor(x => x.ImmediateRisks).MaximumLength(2000);
        RuleFor(x => x.IsolationReason).NotEmpty().When(x => x.IsolationRequired)
            .WithMessage("An isolation reason is required when isolation is indicated.");
        RuleFor(x => x.IsolationReason).MaximumLength(1000);
    }
}
