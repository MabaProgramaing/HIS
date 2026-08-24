using FluentValidation;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.CreateOvertimeRequest;

public sealed class CreateOvertimeRequestCommandValidator : AbstractValidator<CreateOvertimeRequestCommand>
{
    public CreateOvertimeRequestCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.RequestedByEmployeeId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.OvertimeDate).NotEmpty();
        RuleFor(x => x.RequestedHours).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
