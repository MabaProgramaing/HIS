using FluentValidation;

namespace GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;

public sealed class RecordBreakGlassAccessCommandValidator : AbstractValidator<RecordBreakGlassAccessCommand>
{
    public RecordBreakGlassAccessCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
