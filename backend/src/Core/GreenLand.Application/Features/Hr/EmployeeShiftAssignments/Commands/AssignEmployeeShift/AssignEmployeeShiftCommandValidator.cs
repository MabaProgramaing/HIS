using FluentValidation;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Commands.AssignEmployeeShift;

public sealed class AssignEmployeeShiftCommandValidator : AbstractValidator<AssignEmployeeShiftCommand>
{
    public AssignEmployeeShiftCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ShiftId).NotEmpty();
        RuleFor(x => x.EffectiveFrom).NotEmpty();
    }
}
