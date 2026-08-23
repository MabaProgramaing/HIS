using FluentValidation;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Commands.RecordIntakeOutput;

public sealed class RecordIntakeOutputCommandValidator : AbstractValidator<RecordIntakeOutputCommand>
{
    public RecordIntakeOutputCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Category).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AmountMl).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}
