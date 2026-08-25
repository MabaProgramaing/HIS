using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentActionsTaken;

public sealed class RecordSafetyIncidentActionsTakenCommandValidator : AbstractValidator<RecordSafetyIncidentActionsTakenCommand>
{
    public RecordSafetyIncidentActionsTakenCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RootCause).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.CorrectiveActions).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.PreventiveActions).MaximumLength(2000);
    }
}
