using FluentValidation;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.RecordCarePlanProgress;

public sealed class RecordCarePlanProgressCommandValidator : AbstractValidator<RecordCarePlanProgressCommand>
{
    public RecordCarePlanProgressCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Progress).NotEmpty().MaximumLength(2000);
    }
}
