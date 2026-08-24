using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentReturnToWork;

public sealed class RecordSafetyIncidentReturnToWorkCommandValidator : AbstractValidator<RecordSafetyIncidentReturnToWorkCommand>
{
    public RecordSafetyIncidentReturnToWorkCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
