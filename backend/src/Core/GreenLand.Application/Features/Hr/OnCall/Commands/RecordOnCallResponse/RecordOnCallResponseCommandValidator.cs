using FluentValidation;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallResponse;

public sealed class RecordOnCallResponseCommandValidator : AbstractValidator<RecordOnCallResponseCommand>
{
    public RecordOnCallResponseCommandValidator()
    {
        RuleFor(x => x.ActivationId).NotEmpty();
    }
}
