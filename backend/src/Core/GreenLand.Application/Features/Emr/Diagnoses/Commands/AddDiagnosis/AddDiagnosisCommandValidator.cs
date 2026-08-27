using FluentValidation;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;

public sealed class AddDiagnosisCommandValidator : AbstractValidator<AddDiagnosisCommand>
{
    public AddDiagnosisCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.CodeSystem).NotEmpty().When(x => x.DiagnosisDefinitionId is null)
            .WithMessage("Either a diagnosis reference or the code system/code/display parts are required.");
        RuleFor(x => x.Code).NotEmpty().When(x => x.DiagnosisDefinitionId is null);
        RuleFor(x => x.CodeDisplay).NotEmpty().When(x => x.DiagnosisDefinitionId is null);
        RuleFor(x => x.CodeSystem).MaximumLength(64);
        RuleFor(x => x.Code).MaximumLength(64);
        RuleFor(x => x.CodeDisplay).MaximumLength(300);
        RuleFor(x => x.ClinicalText).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.DiagnosisType).IsInEnum();
    }
}
