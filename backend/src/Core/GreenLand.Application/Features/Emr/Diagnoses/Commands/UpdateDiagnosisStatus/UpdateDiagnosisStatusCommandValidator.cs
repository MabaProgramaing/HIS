using FluentValidation;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.UpdateDiagnosisStatus;

public sealed class UpdateDiagnosisStatusCommandValidator : AbstractValidator<UpdateDiagnosisStatusCommand>
{
    public UpdateDiagnosisStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}
