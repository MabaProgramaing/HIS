using FluentValidation;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.RejectAttendanceAdjustment;

public sealed class RejectAttendanceAdjustmentCommandValidator : AbstractValidator<RejectAttendanceAdjustmentCommand>
{
    public RejectAttendanceAdjustmentCommandValidator()
    {
        RuleFor(x => x.AttendanceAdjustmentRequestId).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
