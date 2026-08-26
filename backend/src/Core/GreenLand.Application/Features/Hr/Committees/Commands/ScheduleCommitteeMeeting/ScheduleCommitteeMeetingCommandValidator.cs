using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Commands.ScheduleCommitteeMeeting;

public sealed class ScheduleCommitteeMeetingCommandValidator : AbstractValidator<ScheduleCommitteeMeetingCommand>
{
    public ScheduleCommitteeMeetingCommandValidator()
    {
        RuleFor(x => x.CommitteeId).NotEmpty();
        RuleFor(x => x.QuorumRequired).GreaterThanOrEqualTo(1);
    }
}
