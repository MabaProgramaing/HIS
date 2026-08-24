using FluentValidation;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.RecordFppeProgress;

public sealed class RecordFppeProgressCommandValidator : AbstractValidator<RecordFppeProgressCommand>
{
    public RecordFppeProgressCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CasesReviewed).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Results).MaximumLength(2000);
        RuleFor(x => x.Conditions).MaximumLength(2000);
    }
}
