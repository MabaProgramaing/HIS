using FluentValidation;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;

public sealed class ApproveAttendanceAdjustmentCommandValidator : AbstractValidator<ApproveAttendanceAdjustmentCommand>
{
    public ApproveAttendanceAdjustmentCommandValidator()
    {
        RuleFor(x => x.AttendanceAdjustmentRequestId).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
