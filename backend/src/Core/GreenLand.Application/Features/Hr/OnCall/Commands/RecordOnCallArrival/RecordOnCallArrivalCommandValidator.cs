using FluentValidation;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallArrival;

public sealed class RecordOnCallArrivalCommandValidator : AbstractValidator<RecordOnCallArrivalCommand>
{
    public RecordOnCallArrivalCommandValidator()
    {
        RuleFor(x => x.ActivationId).NotEmpty();
        RuleFor(x => x.WorkDurationMinutes).GreaterThanOrEqualTo(0).When(x => x.WorkDurationMinutes is not null);
        RuleFor(x => x.Allowance).GreaterThanOrEqualTo(0).When(x => x.Allowance is not null);
    }
}
