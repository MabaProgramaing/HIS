using FluentValidation;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.RecordAnatomicalFinding;

public sealed class RecordAnatomicalFindingCommandValidator : AbstractValidator<RecordAnatomicalFindingCommand>
{
    public RecordAnatomicalFindingCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.AnatomicalStructureId).NotEmpty();
        RuleFor(x => x.Laterality).IsInEnum();
        RuleFor(x => x.FindingCategory).IsInEnum();
        RuleFor(x => x.FindingType).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.VerificationStatus).IsInEnum();
        RuleFor(x => x.Position).MaximumLength(200);
        RuleFor(x => x.Surface).MaximumLength(200);
        RuleFor(x => x.Depth).MaximumLength(100);
        RuleFor(x => x.ClinicianNotes).MaximumLength(4000);
        RuleFor(x => x.PainScore).InclusiveBetween(0, 10).When(x => x.PainScore.HasValue)
            .WithMessage("Pain score is 0-10 on the numeric rating scale.");
        RuleFor(x => x.RangeOfMotionItemId).NotEqual(Guid.Empty).When(x => x.RangeOfMotionItemId.HasValue);

        RuleFor(x => x.CodeSystem).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.Code) || !string.IsNullOrWhiteSpace(x.CodeDisplay))
            .WithMessage("A code system is required whenever a code is provided.");
        RuleFor(x => x.Code).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.CodeSystem))
            .WithMessage("A code is required whenever a code system is provided.");
        RuleFor(x => x.CodeDisplay).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.CodeSystem))
            .WithMessage("A display label is required whenever a code system is provided.");
    }
}
