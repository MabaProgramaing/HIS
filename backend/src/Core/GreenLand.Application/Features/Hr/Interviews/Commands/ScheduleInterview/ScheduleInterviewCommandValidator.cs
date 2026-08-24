using FluentValidation;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.ScheduleInterview;

public sealed class ScheduleInterviewCommandValidator : AbstractValidator<ScheduleInterviewCommand>
{
    public ScheduleInterviewCommandValidator()
    {
        RuleFor(x => x.ApplicationId).NotEmpty();
        RuleFor(x => x.InterviewType).IsInEnum();
        RuleFor(x => x.DurationMinutes).GreaterThan(0);
        RuleFor(x => x.Location).MaximumLength(300);
        RuleFor(x => x.VideoLink).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.PanelMembers).ChildRules(panel =>
        {
            panel.RuleFor(p => p.EmployeeId).NotEmpty();
            panel.RuleFor(p => p.ConflictOfInterestNotes).MaximumLength(1000);
        });
    }
}
