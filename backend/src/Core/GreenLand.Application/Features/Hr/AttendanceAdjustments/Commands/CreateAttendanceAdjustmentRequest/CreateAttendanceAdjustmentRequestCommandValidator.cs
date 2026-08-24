using FluentValidation;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.CreateAttendanceAdjustmentRequest;

public sealed class CreateAttendanceAdjustmentRequestCommandValidator : AbstractValidator<CreateAttendanceAdjustmentRequestCommand>
{
    public CreateAttendanceAdjustmentRequestCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.AttendanceDate).NotEmpty();
        RuleFor(x => x.AdjustmentType).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x)
            .Must(x => x.RequestedCheckInAt is not null || x.RequestedCheckOutAt is not null)
            .WithMessage("At least one of the requested check-in or check-out time is required.");
    }
}
