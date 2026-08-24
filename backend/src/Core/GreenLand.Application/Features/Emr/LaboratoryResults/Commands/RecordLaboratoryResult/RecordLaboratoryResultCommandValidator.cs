using FluentValidation;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.RecordLaboratoryResult;

public sealed class RecordLaboratoryResultCommandValidator : AbstractValidator<RecordLaboratoryResultCommand>
{
    public RecordLaboratoryResultCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ClinicalOrderId).NotEmpty();
        RuleFor(x => x.Domain).IsInEnum();
        RuleFor(x => x.TestName).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Panel).MaximumLength(300);
        RuleFor(x => x.SpecimenInfo).MaximumLength(500);
        RuleFor(x => x.Unit).MaximumLength(32);
        RuleFor(x => x.ReferenceRange).MaximumLength(200);
        RuleFor(x => x.Interpretation).MaximumLength(1000);
        RuleFor(x => x.PerformingLaboratory).MaximumLength(300);
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
