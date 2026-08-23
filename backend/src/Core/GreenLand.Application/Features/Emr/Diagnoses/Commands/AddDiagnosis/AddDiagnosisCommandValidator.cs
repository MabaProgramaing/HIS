using FluentValidation;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;

public sealed class AddDiagnosisCommandValidator : AbstractValidator<AddDiagnosisCommand>
{
    public AddDiagnosisCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.CodeSystem).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.CodeDisplay).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ClinicalText).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.DiagnosisType).IsInEnum();
    }
}
