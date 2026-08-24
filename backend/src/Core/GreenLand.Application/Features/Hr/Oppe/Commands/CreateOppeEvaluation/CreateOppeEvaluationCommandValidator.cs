using FluentValidation;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.CreateOppeEvaluation;

public sealed class CreateOppeEvaluationCommandValidator : AbstractValidator<CreateOppeEvaluationCommand>
{
    public CreateOppeEvaluationCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart);
        RuleFor(x => x.MetricsSummary).MaximumLength(4000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
