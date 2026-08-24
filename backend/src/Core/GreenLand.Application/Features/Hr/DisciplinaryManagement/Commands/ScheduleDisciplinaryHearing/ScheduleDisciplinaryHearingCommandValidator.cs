using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ScheduleDisciplinaryHearing;

public sealed class ScheduleDisciplinaryHearingCommandValidator : AbstractValidator<ScheduleDisciplinaryHearingCommand>
{
    public ScheduleDisciplinaryHearingCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.HearingNotes).MaximumLength(2000);
    }
}
