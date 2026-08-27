using FluentValidation;

namespace GreenLand.Application.Features.Emr.Procedures.Commands.RecordProcedure;

public sealed class RecordProcedureCommandValidator : AbstractValidator<RecordProcedureCommand>
{
    public RecordProcedureCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ProcedureName).NotEmpty().When(x => x.ProcedureDefinitionId is null)
            .WithMessage("Either a procedure reference or a procedure name is required.");
        RuleFor(x => x.ProcedureName).MaximumLength(300);
        RuleFor(x => x.Outcome).IsInEnum().When(x => x.Outcome is not null);
        RuleFor(x => x.Indication).MaximumLength(1000);
        RuleFor(x => x.Location).MaximumLength(200);
        RuleFor(x => x.Assistants).MaximumLength(500);
        RuleFor(x => x.Findings).MaximumLength(4000);
        RuleFor(x => x.Complications).MaximumLength(2000);
        RuleFor(x => x.MaterialsUsed).MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(4000);
    }
}
