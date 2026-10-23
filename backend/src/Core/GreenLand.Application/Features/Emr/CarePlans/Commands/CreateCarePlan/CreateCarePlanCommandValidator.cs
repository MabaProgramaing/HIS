using FluentValidation;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;

public sealed class CreateCarePlanCommandValidator : AbstractValidator<CreateCarePlanCommand>
{
    public CreateCarePlanCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ProblemDescription).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Goal).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Intervention).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ResponsibleTeam).MaximumLength(200);
        RuleFor(x => x.OutcomeInstrumentCode).MaximumLength(32);
        RuleFor(x => x.OutcomeTargetScore).NotNull().When(x => !string.IsNullOrWhiteSpace(x.OutcomeInstrumentCode))
            .WithMessage("A measured goal needs its target score.");
    }
}
