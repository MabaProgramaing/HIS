using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;

public sealed class AddFamilyHistoryEntryCommandValidator : AbstractValidator<AddFamilyHistoryEntryCommand>
{
    public AddFamilyHistoryEntryCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Condition).NotEmpty().MaximumLength(300);
        RuleFor(x => x.AgeOfOnset).GreaterThanOrEqualTo(0).When(x => x.AgeOfOnset is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
