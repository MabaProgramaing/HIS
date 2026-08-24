using FluentValidation;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.ScheduleOccupationalHealthAssessment;

public sealed class ScheduleOccupationalHealthAssessmentCommandValidator : AbstractValidator<ScheduleOccupationalHealthAssessmentCommand>
{
    public ScheduleOccupationalHealthAssessmentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.AssessmentType).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
