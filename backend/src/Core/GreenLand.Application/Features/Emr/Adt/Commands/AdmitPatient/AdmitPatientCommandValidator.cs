using FluentValidation;

namespace GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;

public sealed class AdmitPatientCommandValidator : AbstractValidator<AdmitPatientCommand>
{
    public AdmitPatientCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.AdmissionType).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.BedId).NotEmpty();
        RuleFor(x => x.AdmittingDiagnosisText).MaximumLength(500);
    }
}
