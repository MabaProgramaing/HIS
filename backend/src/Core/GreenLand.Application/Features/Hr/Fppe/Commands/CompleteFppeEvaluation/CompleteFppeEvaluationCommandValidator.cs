using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CompleteFppeEvaluation;

public sealed class CompleteFppeEvaluationCommandValidator : AbstractValidator<CompleteFppeEvaluationCommand>
{
    public CompleteFppeEvaluationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FinalDecision).IsInEnum().NotEqual(FppeFinalDecision.Pending);
    }
}
