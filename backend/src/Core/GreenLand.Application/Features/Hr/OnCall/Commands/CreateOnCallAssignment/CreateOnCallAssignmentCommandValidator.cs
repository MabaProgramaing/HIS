using FluentValidation;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;

public sealed class CreateOnCallAssignmentCommandValidator : AbstractValidator<CreateOnCallAssignmentCommand>
{
    public CreateOnCallAssignmentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.ScheduledEnd).GreaterThanOrEqualTo(x => x.ScheduledStart);
    }
}
