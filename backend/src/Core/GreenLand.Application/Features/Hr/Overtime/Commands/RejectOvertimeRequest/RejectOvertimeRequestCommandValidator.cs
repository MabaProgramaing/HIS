using FluentValidation;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.RejectOvertimeRequest;

public sealed class RejectOvertimeRequestCommandValidator : AbstractValidator<RejectOvertimeRequestCommand>
{
    public RejectOvertimeRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
