using FluentValidation;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CreateFppeEvaluation;

public sealed class CreateFppeEvaluationCommandValidator : AbstractValidator<CreateFppeEvaluationCommand>
{
    public CreateFppeEvaluationCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.ReviewerId).NotEmpty();
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart);
        RuleFor(x => x.RequiredCases).GreaterThanOrEqualTo(0).When(x => x.RequiredCases is not null);
    }
}
