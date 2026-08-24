using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PreEmployment.Commands.RecordPreEmploymentCheckResult;

public sealed class RecordPreEmploymentCheckResultCommandValidator : AbstractValidator<RecordPreEmploymentCheckResultCommand>
{
    public RecordPreEmploymentCheckResultCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum().NotEqual(PreEmploymentCheckStatus.NotStarted);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
