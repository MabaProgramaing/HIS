using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CalculateFinalSettlement;

public sealed class CalculateFinalSettlementCommandValidator : AbstractValidator<CalculateFinalSettlementCommand>
{
    public CalculateFinalSettlementCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
