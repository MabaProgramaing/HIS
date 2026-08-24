using FluentValidation;

namespace GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;

public sealed class ClassifyPatientConfidentialityCommandValidator : AbstractValidator<ClassifyPatientConfidentialityCommand>
{
    public ClassifyPatientConfidentialityCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Level).IsInEnum();
    }
}
