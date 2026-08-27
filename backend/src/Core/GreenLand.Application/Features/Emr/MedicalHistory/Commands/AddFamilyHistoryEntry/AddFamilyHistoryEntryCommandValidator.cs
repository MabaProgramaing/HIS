using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;

public sealed class AddFamilyHistoryEntryCommandValidator : AbstractValidator<AddFamilyHistoryEntryCommand>
{
    public AddFamilyHistoryEntryCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Relationship).NotEmpty().When(x => x.RelationshipItemId is null)
            .WithMessage("Either a relationship reference or a relationship is required.");
        RuleFor(x => x.Relationship).MaximumLength(100);
        RuleFor(x => x.Condition).NotEmpty().When(x => x.DiagnosisDefinitionId is null)
            .WithMessage("Either a diagnosis reference or a condition is required.");
        RuleFor(x => x.Condition).MaximumLength(300);
        RuleFor(x => x.AgeOfOnset).GreaterThanOrEqualTo(0).When(x => x.AgeOfOnset is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
