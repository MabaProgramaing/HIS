using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateRisk;

public sealed class UpdateRiskCommandValidator : AbstractValidator<UpdateRiskCommand>
{
    public UpdateRiskCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RiskOfVacancy).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
